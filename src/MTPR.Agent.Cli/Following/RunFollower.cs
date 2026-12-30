using System.Net;
using MTPR.Agent.Cli.CommandLine;
using MTPR.Agent.Client;

namespace MTPR.Agent.Cli.Following;

/// <summary>
/// Follows one run to its end: it shows its events, answers its requests for approval as the mode says, and stops the run when the user
/// asks for it. Other clients can follow the same run; an answer that one of them gave first decides, and the user is told so.
/// A line of the user answers only the request that it was asked for, never a later one. A request that was decided before the run is
/// followed is shown with its decision, and nobody is asked about it any more.
/// </summary>
/// <param name="client">The client of the service.</param>
/// <param name="printer">Shows what happens.</param>
/// <param name="input">Gives the answers of the user, one per line.</param>
/// <param name="mode">How the requests for approval are answered.</param>
internal sealed class RunFollower(AgentServiceClient client, EventPrinter printer, TextReader input, ApprovalMode mode)
{
    // A run waits for the answer to its request before it goes on, so at most one request waits for the user at a time.
    private ApprovalInfo? asked;

    // A console cannot be read without waiting, so a line is read apart from the events, which go on meanwhile. The line belongs to the request
    // that was asked when its reading started: another client can decide that request, and the next one can come, before the user ends the line.
    private Task<string?>? answer;
    private ApprovalInfo? answerFor;
    private bool inputEnded;

    /// <summary>
    /// Follows a run.
    /// </summary>
    /// <param name="session">The session of the run, as the service described it before its events are read.</param>
    /// <param name="run">The run.</param>
    /// <param name="after">The number of the event after which the events of the run are read.</param>
    /// <param name="stop">Cancelled when the user asks to stop the run; the run is then followed to its end.</param>
    /// <returns>How the run ended.</returns>
    /// <exception cref="AgentServiceException">The service refused a request, or it cannot be reached.</exception>
    /// <exception cref="CommandException">The events of the session ended before the end of the run.</exception>
    public async Task<ResultInfo> FollowAsync(SessionInfo session, string run, long after, CancellationToken stop)
    {
        using CancellationTokenSource reading = new();
        await using var events = client.FollowAsync(session.Id, after, reading.Token).GetAsyncEnumerator(reading.Token);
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
                    await client.StopRunAsync(session.Id, run, CancellationToken.None);
                }
                else if (done == answer)
                {
                    await answerAsync(session.Id, run, await answer);
                }
                else if (!await next)
                {
                    throw new CommandException($"The events of the session {session.Id} ended before the end of the run {run}.");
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

    private async Task handleAsync(SessionInfo session, string run, ServiceEvent happened)
    {
        if (happened.Approval is { } approval)
        {
            // A run that is followed from its start tells about the past as well, and its next events say how such a request was decided.
            if (session.WasDecided(happened))
            {
                return;
            }

            if (mode == ApprovalMode.Ask && !inputEnded)
            {
                ask(approval);
            }
            else
            {
                await sendAsync(session.Id, run, approval, mode == ApprovalMode.Yes);
            }
        }
        else if (happened.ApprovalId is { } decided && asked?.Id == decided)
        {
            // Another client answered first, or nobody answered in time. The line that the user writes for it answers nothing.
            asked = null;
        }
    }

    private void ask(ApprovalInfo approval)
    {
        asked = approval;
        printer.Prompt(approval);

        // A line that is still read for an earlier request answers that request only; this one is asked again once that line has come.
        if (answer is null)
        {
            answerFor = approval;
            answer = Task.Run(input.ReadLine);
        }
    }

    private async Task answerAsync(string session, string run, string? line)
    {
        var question = answerFor!;

        answer = null;
        answerFor = null;

        if (line is null)
        {
            // Without input the user cannot answer, so the request that waits is denied, and so is every request after it.
            inputEnded = true;
            printer.InputEnded();

            if (asked is { } waiting)
            {
                asked = null;
                await sendAsync(session, run, waiting, approved: false);
            }

            return;
        }

        if (asked?.Id == question.Id)
        {
            asked = null;
            await sendAsync(session, run, question, line.Trim().ToUpperInvariant() is "Y" or "YES");

            return;
        }

        // The line was written for a request that another client decided, or that expired, so it answers no other request.
        printer.Late(question);

        if (asked is { } next)
        {
            ask(next);
        }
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
