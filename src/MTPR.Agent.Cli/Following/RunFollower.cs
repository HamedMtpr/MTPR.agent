using System.Net;
using MTPR.Agent.Cli.CommandLine;
using MTPR.Agent.Client;

namespace MTPR.Agent.Cli.Following;

/// <summary>
/// Follows one run to its end: it shows its events, answers its requests for approval as the mode says, and stops the run when the user
/// asks for it. Other clients can follow the same run; an answer that one of them gave first decides, and the user is told so.
/// </summary>
/// <param name="client">The client of the service.</param>
/// <param name="printer">Shows what happens.</param>
/// <param name="input">Gives the answers of the user, one per line.</param>
/// <param name="mode">How the requests for approval are answered.</param>
internal sealed class RunFollower(AgentServiceClient client, EventPrinter printer, TextReader input, ApprovalMode mode)
{
    // A run waits for the answer to its request before it goes on, so it has one request at a time that the user is asked about.
    private ApprovalInfo? question;
    private bool waiting;
    private Task<string?>? answer;
    private bool inputEnded;

    /// <summary>
    /// Follows a run.
    /// </summary>
    /// <param name="session">The session of the run.</param>
    /// <param name="run">The run.</param>
    /// <param name="after">The number of the event after which the events of the run are read.</param>
    /// <param name="stop">Cancelled when the user asks to stop the run; the run is then followed to its end.</param>
    /// <returns>How the run ended.</returns>
    /// <exception cref="AgentServiceException">The service refused a request, or it cannot be reached.</exception>
    /// <exception cref="CommandException">The events of the session ended before the end of the run.</exception>
    public async Task<ResultInfo> FollowAsync(string session, string run, long after, CancellationToken stop)
    {
        using CancellationTokenSource reading = new();
        await using var events = client.FollowAsync(session, after, reading.Token).GetAsyncEnumerator(reading.Token);
        TaskCompletionSource stopped = new(TaskCreationOptions.RunContinuationsAsynchronously);

        await using var registration = stop.Register(() => stopped.TrySetResult());

        var next = events.MoveNextAsync().AsTask();
        var stopping = stopped.Task;

        try
        {
            while (true)
            {
                Task[] waits = answer is null ? [next, stopping] : [next, stopping, answer];
                var done = await Task.WhenAny(waits);

                if (done == stopping)
                {
                    // Once asked, the run is followed to its end.
                    stopping = new TaskCompletionSource().Task;
                    printer.Stopping(run);
                    await client.StopRunAsync(session, run, CancellationToken.None);
                }
                else if (done == answer)
                {
                    await answerAsync(session, run, await answer);
                }
                else if (!await next)
                {
                    throw new CommandException($"The events of the session {session} ended before the end of the run {run}.");
                }
                else
                {
                    var happened = events.Current;

                    // The events of the session are read from where the run started, and those of other runs belong to no one here.
                    if (happened.Run == run)
                    {
                        printer.Print(happened);

                        if (happened.Result is { } result)
                        {
                            return result;
                        }

                        await handleAsync(session, run, happened);
                    }

                    next = events.MoveNextAsync().AsTask();
                }
            }
        }
        finally
        {
            // A read of the events that still waits ends before the events are put away, also when a request to the service failed.
            await reading.CancelAsync();
            await next.ContinueWith(static _ => { }, CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
        }
    }

    private async Task handleAsync(string session, string run, ServiceEvent happened)
    {
        if (happened.Approval is { } approval)
        {
            if (mode == ApprovalMode.Ask && !inputEnded)
            {
                question = approval;
                waiting = true;
                printer.Prompt(approval);

                // A console cannot be read without waiting, so the line is read apart from the events, which go on meanwhile.
                answer ??= Task.Run(input.ReadLine);
            }
            else
            {
                await sendAsync(session, run, approval, mode == ApprovalMode.Yes);
            }
        }
        else if (happened.ApprovalId is { } decided && question?.Id == decided)
        {
            // Another client answered first, or nobody answered in time. A line that the user writes now answers nothing.
            waiting = false;
        }
    }

    private async Task answerAsync(string session, string run, string? line)
    {
        answer = null;

        // Without input the user cannot answer, so the request is denied, and so is every request after it.
        inputEnded = line is null;

        // A line is read only once a question was asked.
        var approval = question!;

        if (!waiting)
        {
            printer.Late(approval);

            return;
        }

        waiting = false;
        await sendAsync(session, run, approval, line?.Trim().ToUpperInvariant() is "Y" or "YES");
    }

    private async Task sendAsync(string session, string run, ApprovalInfo approval, bool approved)
    {
        try
        {
            await client.AnswerAsync(session, run, approval.Id, approved, CancellationToken.None);
        }
        catch (AgentServiceException exception) when (exception.Status == HttpStatusCode.Conflict)
        {
            printer.Late(approval);
        }
    }
}
