using MTPR.Agent.ProviderSimulator.Models;
using MTPR.Agent.ProviderSimulator.Protocols;

namespace MTPR.Agent.ProviderSimulator.CommandLine;

/// <summary>
/// Writes exchanges and runs as text for a responder who reads them: a person, or an assistant that runs the commands.
/// </summary>
internal static class ExchangePrinter
{
    /// <summary>
    /// Writes one line about an exchange.
    /// </summary>
    public static void WriteLine(TextWriter output, Exchange exchange)
    {
        var answer = exchange.Answer is null ? string.Empty : $" by '{exchange.AnsweredBy}'";
        var note = exchange.Note is null ? string.Empty : $" {exchange.Note}";

        output.WriteLine(
            $"Request {exchange.Id}: call {exchange.Sequence} of the run '{exchange.Run}' to '{exchange.Provider}', model '{exchange.Model}', "
            + $"{exchange.PromptTokens} + {exchange.CompletionTokens} tokens, {exchange.State}{answer}.{note}");
    }

    /// <summary>
    /// Writes an exchange with its messages: what its request adds to the conversation, or the whole conversation.
    /// </summary>
    public static void Write(TextWriter output, Exchange exchange, bool full)
    {
        WriteLine(output, exchange);
        output.WriteLine($"The caller expects {(exchange.Streamed ? "a streamed" : "a complete")} answer.");

        // In the native form the instructions neither describe a call nor list the tools: the request offers them, and the responder has to know them.
        var tools = OfferedTool.From(exchange.Parameters);

        if (tools.Count > 0)
        {
            output.WriteLine(
                $"The request offers {tools.Count} tool(s) in the native form of its protocol. Answer a call as a fenced block named tool_call that holds"
                + " a JSON object with the \"name\" of the tool and its \"arguments\"; the simulator delivers every such block as a call of the protocol.");

            foreach (var tool in tools)
            {
                output.WriteLine($"- {tool.Name}: {tool.Description}");
                output.WriteLine($"  Arguments schema: {tool.Schema}");
            }
        }

        if (full || exchange.Extends is null)
        {
            output.WriteLine($"The conversation has {exchange.MessageCount} message(s):");
        }
        else
        {
            output.WriteLine($"The request extends call {exchange.Extends} of the run by {exchange.Added.Count} of its {exchange.MessageCount} message(s):");
        }

        foreach (var message in full ? exchange.Messages! : exchange.Added)
        {
            output.WriteLine();
            output.WriteLine($"[{message.Role}]");
            output.WriteLine(message.Text);
        }

        if (exchange.Answer is { } answer)
        {
            output.WriteLine();
            output.WriteLine(answer.Failure is { } failure ? $"[answer: failure '{failure.Kind}' {failure.Status}]" : $"[answer: {answer.Finish}]");
            output.WriteLine(answer.Text);
        }
    }

    /// <summary>
    /// Writes one line about a run.
    /// </summary>
    public static void WriteLine(TextWriter output, SimulatorRun run)
    {
        var replays = run.Replays is null ? string.Empty : $" of '{run.Replays}'{(run.Strict ? ", strict" : string.Empty)}";
        var current = run.Current ? " This is the current run." : string.Empty;

        output.WriteLine(
            $"Run '{run.Name}' ({run.Source}{replays}): {run.Exchanges} exchange(s), {run.Waiting} waiting, {run.Departures} departure(s).{current}");
    }
}
