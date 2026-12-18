using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using MTPR.Agent.ProviderSimulator.Models;
using MTPR.Agent.ProviderSimulator.Protocols;
using MTPR.Agent.ProviderSimulator.Recordings;

namespace MTPR.Agent.ProviderSimulator.Store;

/// <summary>
/// Keeps the runs and their exchanges in a SQLite database. A request is stored as what it adds to the conversation of an earlier request,
/// so the conversation of a long run is stored once. One simulator owns a database for as long as it runs.
/// </summary>
internal sealed class ExchangeStore : IDisposable
{
    /// <summary>
    /// The parameter that the body of an imported request holds when its recording says that the request offered tools. An imported request
    /// has no body of its own, so this one keeps the form of its run, and the run is written again as it was imported.
    /// </summary>
    public const string OfferedToolsParameter = "offeredTools";

    private const int schemaVersion = 1;
    private const int databaseIsBusy = 5;

    private const string schema = """
        CREATE TABLE runs (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            name TEXT NOT NULL UNIQUE,
            source TEXT NOT NULL,
            replays TEXT NULL,
            strict INTEGER NOT NULL,
            created_at TEXT NOT NULL);
        CREATE TABLE exchanges (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            run_id INTEGER NOT NULL REFERENCES runs (id),
            sequence INTEGER NOT NULL,
            provider TEXT NOT NULL,
            model TEXT NOT NULL,
            streamed INTEGER NOT NULL,
            parameters TEXT NOT NULL,
            extends INTEGER NULL,
            added TEXT NOT NULL,
            message_count INTEGER NOT NULL,
            conversation_hash TEXT NOT NULL,
            state TEXT NOT NULL,
            answer TEXT NULL,
            answered_by TEXT NULL,
            note TEXT NULL,
            departed INTEGER NOT NULL,
            prompt_tokens INTEGER NOT NULL,
            completion_tokens INTEGER NOT NULL,
            received_at TEXT NOT NULL,
            answered_at TEXT NULL,
            UNIQUE (run_id, sequence));
        CREATE INDEX exchanges_by_state ON exchanges (state);
        PRAGMA user_version = 1;
        """;

    private const string selectRuns = """
        SELECT r.id, r.name, r.source, r.replays, r.strict, r.created_at,
               (SELECT COUNT(*) FROM exchanges e WHERE e.run_id = r.id),
               (SELECT COUNT(*) FROM exchanges e WHERE e.run_id = r.id AND e.state = 'waiting'),
               (SELECT COUNT(*) FROM exchanges e WHERE e.run_id = r.id AND e.departed = 1)
        FROM runs r
        """;

    private const string selectExchanges = """
        SELECT e.id, r.name, e.run_id, e.sequence, e.provider, e.model, e.streamed, e.parameters, e.extends, e.added,
               e.message_count, e.conversation_hash, e.state, e.answer, e.answered_by, e.note, e.departed,
               e.prompt_tokens, e.completion_tokens, e.received_at, e.answered_at
        FROM exchanges e JOIN runs r ON r.id = e.run_id
        """;

    private const string insertExchange = """
        INSERT INTO exchanges (
            run_id, sequence, provider, model, streamed, parameters, extends, added, message_count, conversation_hash,
            state, answer, answered_by, note, departed, prompt_tokens, completion_tokens, received_at, answered_at)
        VALUES (
            $run, $sequence, $provider, $model, $streamed, $parameters, $extends, $added, $count, $hash,
            $state, $answer, $by, NULL, 0, $prompt, 0, $at, $answered);
        SELECT last_insert_rowid();
        """;

    private readonly SqliteConnection connection;
    private readonly Lock gate = new();

    /// <summary>
    /// Opens the database, creates it when it does not exist, and takes it for this simulator alone.
    /// </summary>
    /// <param name="databasePath">The path of the database file.</param>
    /// <exception cref="SimulatorException">Another simulator uses the database, or the file is not a database of this simulator.</exception>
    public ExchangeStore(string databasePath)
    {
        DatabasePath = Path.GetFullPath(databasePath);
        Directory.CreateDirectory(Path.GetDirectoryName(DatabasePath)!);
        connection = new(new SqliteConnectionStringBuilder { DataSource = DatabasePath, Pooling = false, DefaultTimeout = 1 }.ToString());

        try
        {
            connection.Open();

            // The lock is taken now and kept until the store is closed, so a second simulator on the same file fails when it starts.
            execute("PRAGMA locking_mode = EXCLUSIVE; BEGIN EXCLUSIVE; COMMIT;");
            prepare();
        }
        catch (SqliteException exception)
        {
            connection.Dispose();

            var reason = exception.SqliteErrorCode == databaseIsBusy ? "Another simulator uses it." : exception.Message;

            throw new SimulatorException(SimulatorProblem.Conflict, $"The database '{DatabasePath}' cannot be used. {reason}", exception);
        }
        catch (SimulatorException)
        {
            connection.Dispose();

            throw;
        }
    }

    /// <summary>
    /// Gets the full path of the database file.
    /// </summary>
    public string DatabasePath { get; }

    /// <summary>
    /// Creates a run.
    /// </summary>
    /// <exception cref="SimulatorException">The name cannot be used, or a run has it already.</exception>
    public SimulatorRun CreateRun(string name, string source, string? replays, bool strict, DateTimeOffset now)
    {
        if (!RunNames.IsValid(name))
        {
            throw new SimulatorException(
                SimulatorProblem.Invalid,
                $"The name '{name}' cannot be used for a run. A name starts with a letter or a digit and consists of at most 100 letters, digits, dots, underscores and hyphens.");
        }

        lock (gate)
        {
            if (FindRun(name) is not null)
            {
                throw new SimulatorException(SimulatorProblem.Conflict, $"A run with the name '{name}' exists already.");
            }

            execute(
                "INSERT INTO runs (name, source, replays, strict, created_at) VALUES ($name, $source, $replays, $strict, $at);",
                ("$name", name),
                ("$source", source),
                ("$replays", replays),
                ("$strict", strict),
                ("$at", textOf(now)));

            return FindRun(name)!;
        }
    }

    /// <returns>The run with the name, or <see langword="null"/>.</returns>
    public SimulatorRun? FindRun(string name) => query(selectRuns + " WHERE r.name = $name;", readRun, ("$name", name)).SingleOrDefault();

    /// <returns>Every run, the oldest first.</returns>
    public IReadOnlyList<SimulatorRun> ListRuns() => query(selectRuns + " ORDER BY r.id;", readRun);

    /// <returns>The wanted name, or the wanted name with a number when a run has it already.</returns>
    public string FreeRunName(string wanted)
    {
        lock (gate)
        {
            var name = wanted;

            for (var number = 2; FindRun(name) is not null; number++)
            {
                name = $"{wanted}-{number}";
            }

            return name;
        }
    }

    /// <summary>
    /// Stores a request that waits for its answer, as what it adds to the longest conversation of its run that it continues.
    /// </summary>
    public Exchange AddExchange(long runId, string provider, ProviderCall call, DateTimeOffset now)
    {
        lock (gate)
        {
            var hashes = ConversationHash.Prefixes(call.Messages);

            // The request extends the earlier request whose whole conversation is the beginning of this one.
            // A request that was sent again extends itself by nothing.
            var extended = query(
                """
                SELECT sequence, message_count, conversation_hash FROM exchanges
                WHERE run_id = $run AND message_count BETWEEN 1 AND $count
                ORDER BY message_count DESC, sequence DESC;
                """,
                reader => (Sequence: reader.GetInt32(0), Count: reader.GetInt32(1), Hash: reader.GetString(2)),
                ("$run", runId),
                ("$count", hashes.Count))
                .FirstOrDefault(candidate => hashes[candidate.Count - 1] == candidate.Hash);

            var id = insert(
                runId,
                Convert.ToInt32(scalar("SELECT COALESCE(MAX(sequence), 0) + 1 FROM exchanges WHERE run_id = $run;", ("$run", runId)), CultureInfo.InvariantCulture),
                provider,
                call.Model,
                call.Streamed,
                call.Parameters,
                extended.Count == 0 ? null : extended.Sequence,
                [.. call.Messages.Skip(extended.Count)],
                hashes.Count,
                hashes[^1],
                call.Messages.Sum(message => message.Text.Length),
                answer: null,
                now);

            return FindExchange(id)!;
        }
    }

    /// <summary>
    /// Stores the answer of an exchange and the state that it ends in.
    /// </summary>
    public Exchange Finish(long exchangeId, string state, SimulatedAnswer answer, string answeredBy, string? note, bool departed, int completionTokens, DateTimeOffset now)
    {
        lock (gate)
        {
            execute(
                """
                UPDATE exchanges
                SET state = $state, answer = $answer, answered_by = $by, note = $note, departed = $departed, completion_tokens = $tokens, answered_at = $at
                WHERE id = $id;
                """,
                ("$state", state),
                ("$answer", JsonSerializer.Serialize(answer, SimulatorJson.Compact)),
                ("$by", answeredBy),
                ("$note", note),
                ("$departed", departed),
                ("$tokens", completionTokens),
                ("$at", textOf(now)),
                ("$id", exchangeId));

            return FindExchange(exchangeId)!;
        }
    }

    /// <returns>The exchange with the number, or <see langword="null"/>.</returns>
    public Exchange? FindExchange(long id) => query(selectExchanges + " WHERE e.id = $id;", readExchange, ("$id", id)).SingleOrDefault();

    /// <returns>The exchanges of a run in the order of their requests.</returns>
    public IReadOnlyList<Exchange> ListExchanges(long runId) =>
        query(selectExchanges + " WHERE e.run_id = $run ORDER BY e.sequence;", readExchange, ("$run", runId));

    /// <returns>The requests that wait for an answer, the oldest first.</returns>
    public IReadOnlyList<Exchange> ListWaiting() =>
        query(selectExchanges + " WHERE e.state = 'waiting' ORDER BY e.id;", readExchange);

    /// <returns>The whole conversation of the request of an exchange.</returns>
    public IReadOnlyList<ConversationMessage> Conversation(Exchange exchange)
    {
        lock (gate)
        {
            Stack<IReadOnlyList<ConversationMessage>> parts = new([exchange.Added]);

            // Every exchange holds what it adds, so the conversation is collected along the exchanges that it extends.
            for (var extended = exchange.Extends; extended is not null;)
            {
                var (earlier, added) = query(
                    "SELECT extends, added FROM exchanges WHERE run_id = $run AND sequence = $sequence;",
                    reader => (Extends: reader.IsDBNull(0) ? (int?)null : reader.GetInt32(0), Added: messagesOf(reader.GetString(1))),
                    ("$run", exchange.RunId),
                    ("$sequence", extended))
                    .Single();

                parts.Push(added);
                extended = earlier;
            }

            return [.. parts.SelectMany(part => part)];
        }
    }

    /// <summary>
    /// Stores a recording as a run of its own, with every exchange answered as the recording says.
    /// </summary>
    /// <exception cref="SimulatorException">The name cannot be used, or a run has it already.</exception>
    public SimulatorRun ImportRun(string name, Recording recording, DateTimeOffset now)
    {
        lock (gate)
        {
            using var transaction = connection.BeginTransaction();
            var run = CreateRun(name, AnswerSources.Recording, replays: null, strict: false, now);

            // What the hash and the size of every conversation are, so that an exchange is hashed from the one that it extends.
            List<(int Count, string Hash, int Characters)> conversations = [];

            foreach (var exchange in recording.Exchanges)
            {
                var (count, hash, characters) = exchange.Extends is { } extended ? conversations[extended - 1] : (0, string.Empty, 0);

                foreach (var message in exchange.Added)
                {
                    hash = ConversationHash.Extend(hash, message);
                    count++;
                    characters += message.Text.Length;
                }

                conversations.Add((count, hash, characters));
                insert(
                    run.Id,
                    conversations.Count,
                    exchange.Provider ?? string.Empty,
                    exchange.Model ?? string.Empty,
                    exchange.Streamed,
                    exchange.OfferedTools ? $$"""{"{{OfferedToolsParameter}}":true}""" : "{}",
                    exchange.Extends,
                    exchange.Added,
                    count,
                    hash,
                    characters,
                    exchange.Answer,
                    now);
            }

            transaction.Commit();

            return FindRun(name)!;
        }
    }

    /// <inheritdoc />
    public void Dispose() => connection.Dispose();

    private void prepare()
    {
        var version = Convert.ToInt32(scalar("PRAGMA user_version;"), CultureInfo.InvariantCulture);

        if (version == 0)
        {
            execute(schema);
        }
        else if (version != schemaVersion)
        {
            throw new SimulatorException(
                SimulatorProblem.Conflict,
                $"The database '{DatabasePath}' has the version {version}, and this simulator works with the version {schemaVersion}. Use another file.");
        }

        // Nobody waits for the answer of a request that a simulator left behind when it stopped.
        execute(
            """
            UPDATE exchanges
            SET state = 'abandoned', answer = $answer, answered_by = 'simulator', note = $note, answered_at = received_at
            WHERE state = 'waiting';
            """,
            ("$answer", JsonSerializer.Serialize(SimulatedAnswer.Failing(FailureKind.Disconnect), SimulatorJson.Compact)),
            ("$note", "The simulator stopped before there was an answer."));
    }

    private long insert(
        long runId,
        int sequence,
        string provider,
        string model,
        bool streamed,
        string parameters,
        int? extends,
        IReadOnlyList<ConversationMessage> added,
        int messageCount,
        string conversationHash,
        int characters,
        SimulatedAnswer? answer,
        DateTimeOffset now) =>
        (long)scalar(
            insertExchange,
            ("$run", runId),
            ("$sequence", sequence),
            ("$provider", provider),
            ("$model", model),
            ("$streamed", streamed),
            ("$parameters", parameters),
            ("$extends", extends),
            ("$added", JsonSerializer.Serialize(added, SimulatorJson.Compact)),
            ("$count", messageCount),
            ("$hash", conversationHash),
            ("$state", answer is null ? ExchangeStates.Waiting : ExchangeStates.Answered),
            ("$answer", answer is null ? null : JsonSerializer.Serialize(answer, SimulatorJson.Compact)),
            ("$by", answer is null ? null : AnswerSources.Recording),
            ("$prompt", TokenEstimate.Of(characters)),
            ("$at", textOf(now)),
            ("$answered", answer is null ? null : textOf(now)))!;

    private static SimulatorRun readRun(SqliteDataReader reader) =>
        new()
        {
            Id = reader.GetInt64(0),
            Name = reader.GetString(1),
            Source = reader.GetString(2),
            Replays = textOrNull(reader, 3),
            Strict = reader.GetBoolean(4),
            CreatedAt = dateOf(reader.GetString(5)),
            Exchanges = reader.GetInt32(6),
            Waiting = reader.GetInt32(7),
            Departures = reader.GetInt32(8),
        };

    private static Exchange readExchange(SqliteDataReader reader) =>
        new()
        {
            Id = reader.GetInt64(0),
            Run = reader.GetString(1),
            RunId = reader.GetInt64(2),
            Sequence = reader.GetInt32(3),
            Provider = reader.GetString(4),
            Model = reader.GetString(5),
            Streamed = reader.GetBoolean(6),
            Parameters = JsonElement.Parse(reader.GetString(7)),
            Extends = reader.IsDBNull(8) ? null : reader.GetInt32(8),
            Added = messagesOf(reader.GetString(9)),
            MessageCount = reader.GetInt32(10),
            ConversationHash = reader.GetString(11),
            State = reader.GetString(12),
            Answer = textOrNull(reader, 13) is { } answer ? JsonSerializer.Deserialize<SimulatedAnswer>(answer, SimulatorJson.Compact) : null,
            AnsweredBy = textOrNull(reader, 14),
            Note = textOrNull(reader, 15),
            Departed = reader.GetBoolean(16),
            PromptTokens = reader.GetInt32(17),
            CompletionTokens = reader.GetInt32(18),
            ReceivedAt = dateOf(reader.GetString(19)),
            AnsweredAt = textOrNull(reader, 20) is { } answered ? dateOf(answered) : null,
        };

    private static string? textOrNull(SqliteDataReader reader, int column) => reader.IsDBNull(column) ? null : reader.GetString(column);

    private static List<ConversationMessage> messagesOf(string json) =>
        JsonSerializer.Deserialize<List<ConversationMessage>>(json, SimulatorJson.Compact)!;

    private static string textOf(DateTimeOffset time) => time.ToString("O", CultureInfo.InvariantCulture);

    private static DateTimeOffset dateOf(string text) => DateTimeOffset.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);

    private void execute(string sql, params (string Name, object? Value)[] parameters)
    {
        lock (gate)
        {
            using var command = commandOf(sql, parameters);

            command.ExecuteNonQuery();
        }
    }

    private object? scalar(string sql, params (string Name, object? Value)[] parameters)
    {
        lock (gate)
        {
            using var command = commandOf(sql, parameters);

            return command.ExecuteScalar();
        }
    }

    private List<T> query<T>(string sql, Func<SqliteDataReader, T> read, params (string Name, object? Value)[] parameters)
    {
        lock (gate)
        {
            using var command = commandOf(sql, parameters);
            using var reader = command.ExecuteReader();
            List<T> rows = [];

            while (reader.Read())
            {
                rows.Add(read(reader));
            }

            return rows;
        }
    }

    // Every statement of the store is a constant of this class, and every value reaches the database as a parameter.
    private SqliteCommand commandOf(string sql, (string Name, object? Value)[] parameters)
    {
        var command = connection.CreateCommand();

        command.CommandText = sql;

        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        }

        return command;
    }
}
