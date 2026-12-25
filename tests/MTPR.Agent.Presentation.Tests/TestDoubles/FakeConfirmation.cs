using MTPR.Agent.Presentation.Services;

namespace MTPR.Agent.Presentation.Tests.TestDoubles;

/// <summary>
/// Answers the questions of the application as the test says, one answer after the other. A question that the test expects no answer to
/// fails the test.
/// </summary>
public sealed class FakeConfirmation : IConfirmation
{
    public List<string> Questions { get; } = [];

    public Queue<bool> Answers { get; } = new();

    /// <summary>
    /// Gets or sets what happens while the next question is open.
    /// </summary>
    public Func<Task>? WhileOpen { get; set; }

    public async Task<bool> ConfirmAsync(string question)
    {
        var meanwhile = WhileOpen;

        WhileOpen = null;
        Questions.Add(question);

        if (meanwhile is not null)
        {
            await meanwhile();
        }

        return Answers.Dequeue();
    }
}
