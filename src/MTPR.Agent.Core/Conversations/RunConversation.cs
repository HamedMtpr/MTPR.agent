using System.Collections.Immutable;
using MTPR.Agent.Core.Abstractions.Agents;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Runners;

namespace MTPR.Agent.Core.Conversations;

/// <summary>
/// Joins the run of one message with the conversation that the message belongs to. The run starts with everything that the user wrote and the agent
/// answered, with every step of the run before it, and with the steps of older runs in short form. It starts with a digest of the earlier messages
/// instead when another service, model or form of the tool calls answers from now on, because what one of them wrote is not made for another one,
/// and when what stays in full leaves too little of the limit of the conversation for the steps of the run.
/// </summary>
/// <param name="conversation">The conversation, whose service the host has set for this run.</param>
/// <param name="session">The state of the message: its changes, and what an independent review reads as its task.</param>
/// <param name="options">The model, the form of the tool calls and the limit of the conversation.</param>
/// <param name="workspace">Reads which files changed between two messages.</param>
/// <param name="logger">Receives what the run starts with.</param>
internal sealed class RunConversation(
    AgentConversation conversation,
    CodingSession session,
    AgentOptions options,
    WorkspaceStateReader workspace,
    IAgentLogger logger) : IRunConversation
{
    private const string unanswered = "(The run ended here without an answer.)";
    private const string unreturned = "Failed\nThe run ended before this call returned a result.";

    // The host may prepare the next message with another service while this one is still answered, so what identifies this run is read once.
    private readonly string identity = $"{conversation.Service}|{options.Model}|{options.ToolCalls}";
    private readonly int maxCharacters = options.MaxConversationCharacters ?? AgentOptions.DefaultMaxConversationCharacters;

    // Where the message of this run is in its conversation: at the start of a new one and of a digest, and otherwise after the earlier messages.
    private int start;

    /// <inheritdoc />
    public async Task<AgentExecutionState?> ContinueAsync(
        IAgentTask task,
        Func<ToolCallForm, string, string> instructionsOf,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(task);
        ArgumentNullException.ThrowIfNull(instructionsOf);

        start = 0;

        if (conversation.Kept is not { } kept)
        {
            return null;
        }

        session.SetTaskRequirements(ConversationText.RequirementsOf(conversation.Turns, task.Description));
        session.SetVerifiedEarlier(kept.Verified);

        var message = ConversationText.WithNotes(task.Description, await noteAsync(kept, cancellationToken));

        if (kept.Identity != identity)
        {
            return digest(kept, message, instructionsOf, "another service, another model or another form of the tool calls answers from now on");
        }

        // The instructions are built again: the permissions, and with them the workflow, can be others than those of the message before.
        // When they are the same, the text is the same, and the provider finds the start of the conversation in its cache.
        var continued = kept.State.Conversation.WithInstructions(instructionsOf(kept.State.ToolCalls, kept.State.Context));

        continued.AddUserMessage(message);
        continued.Keep(continued.Messages.Count - 1);

        // What stays in full is sent with every call of the run. A run that has less than a quarter of the limit for its own steps
        // would lose what it just read, and read it again.
        return ConversationCompactor.KeptLengthOf(continued) > maxCharacters - (maxCharacters / 4)
            ? digest(kept, message, instructionsOf, $"what stays of it in full takes more than three quarters of the {maxCharacters} characters that it can have")
            : goOn(kept, continued);
    }

    /// <inheritdoc />
    public async Task KeepAsync(IAgentTask task, AgentExecutionState state, AgentResult result, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(task);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(result);

        close(state.Conversation, result.Status);

        var changed = session.ChangedPaths.Select(workspace.PathOf).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var left = await workspace.ReadAsync(commit: null, cancellationToken);

        conversation.Add(new(task.Description, result.Summary, result.Status, changed), new(state, start, identity, left, verifiedIn(left, result)));
    }

    private async Task<List<string>> noteAsync(KeptConversation kept, CancellationToken cancellationToken)
    {
        List<string> notes = [];
        var last = conversation.Turns[^1];

        if (last.Status != AgentStatus.Succeeded)
        {
            notes.Add(ConversationText.NoteOnUnanswered(last));
        }

        // The workspace is compared with the commit of the earlier state, so that a commit between the messages changes no file by itself.
        if (kept.Workspace is not { } left || await workspace.ReadAsync(left.Commit, cancellationToken) is not { } present)
        {
            return notes;
        }

        if (present.ChangedSince(left) is { Count: > 0 } changed)
        {
            notes.Add(ConversationText.NoteOnChanges(changed));
            log(AgentEventKind.WorkspaceChanged, notes[^1]);
        }

        return notes;
    }

    private AgentExecutionState goOn(KeptConversation kept, Conversation continued)
    {
        var shortened = ConversationCompactor.Condense(continued, kept.Start);

        if (shortened > 0)
        {
            log(AgentEventKind.ConversationCompacted, $"{shortened} message(s) of earlier runs were shortened; what the user wrote and the answers stay in full.");
        }

        start = continued.Messages.Count - 1;

        return kept.State.Next(continued);
    }

    private AgentExecutionState digest(KeptConversation kept, string message, Func<ToolCallForm, string, string> instructionsOf, string reason)
    {
        log(AgentEventKind.ConversationDigested, $"The conversation goes on with a digest of its {conversation.Turns.Count} earlier message(s), because {reason}.");

        var digested = new Conversation(instructionsOf(options.ToolCalls, kept.State.Context));

        digested.AddUserMessage(ConversationText.DigestOf(conversation.Turns, message, maxCharacters));

        return new(digested, options.ToolCalls, kept.State.Context);
    }

    // A run can end at any point. The next message needs a conversation that a provider accepts: every call has its result,
    // and an answer stands between two messages of the user.
    private void close(Conversation messages, AgentStatus status)
    {
        var results = messages.Messages.Reverse().TakeWhile(message => message.Role == ChatRole.Tool).Count();

        foreach (var call in messages.Messages[^(results + 1)].ToolCalls.Skip(results).ToList())
        {
            messages.AddToolResult(call.Id, call.Name, unreturned, isError: true);
        }

        if (messages.Messages[^1].Role != ChatRole.Assistant)
        {
            messages.AddAssistantMessage(unanswered);
        }
        else if (status == AgentStatus.Succeeded)
        {
            messages.Keep(messages.Messages.Count - 1);
        }

        messages.Keep(start);
    }

    // A run that changed something completes only when everything that is not committed was built, tested and reviewed. Every other run
    // verified nothing, and leaves the verification of the files that it did not change as it was.
    private IReadOnlyDictionary<string, string> verifiedIn(WorkspaceState? left, AgentResult result)
    {
        if (left is null)
        {
            return ImmutableDictionary<string, string>.Empty;
        }

        return result.Status == AgentStatus.Succeeded && session.ChangedPaths.Count > 0
            ? left.Files
            : left.Files.Where(file => conversation.Kept?.Verified.GetValueOrDefault(file.Key) == file.Value).ToDictionary(StringComparer.Ordinal);
    }

    private void log(AgentEventKind kind, string message) => logger.Log(new(kind, 0, message));
}
