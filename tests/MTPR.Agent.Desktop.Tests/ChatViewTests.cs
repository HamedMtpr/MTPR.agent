using System.Net;
using System.Net.Http.Json;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MTPR.Agent.Client;
using MTPR.Agent.Desktop.Views;
using MTPR.Agent.Presentation;
using MTPR.Agent.Presentation.Chat;
using MTPR.Agent.Presentation.Tests.TestDoubles;
using NSubstitute.ExceptionExtensions;
using Icon = Avalonia.Controls.Shapes.Path;

namespace MTPR.Agent.Desktop.Tests;

/// <summary>
/// The view of the chat on the headless platform. The tests give it the events of a session, as the service reports them, and look at it as
/// the user does: at what it shows, at where that stands, and at what a click, a key or the wheel of the mouse does.
/// </summary>
public sealed class ChatViewTests
{
    private const string calculator = "src/Shipping/ShippingCalculator.cs";
    private const string calculatorTests = "tests/Shipping.Tests/ShippingCalculatorTests.cs";

    private const string raised = """
        @@ -18,7 +18,7 @@ public sealed class ShippingCalculator
             private static decimal surchargeOf(Zone zone) => zone switch
             {
                 Zone.Domestic => 0m,
        -        Zone.Remote => 0.15m,
        +        Zone.Remote => 0.20m,
                 _ => 0.05m,
             };
         }
        """;

    private const string tested = """
        @@ -31,4 +31,12 @@ public sealed class ShippingCalculatorTests
                 calculator.Charge(3m, Zone.Domestic).Should().Be(15.50m);
             }
        +
        +    [Fact]
        +    public void Charge_Should_AddTheSurchargeOfARemoteZone()
        +    {
        +        ShippingCalculator calculator = new();
        +
        +        calculator.Charge(3m, Zone.Remote).Should().Be(18.60m);
        +    }
         }
        """;

    private const string answer = """
        The surcharge of the zone `Remote` is **20 %** now, and a test holds it.

        ## What changed

        1. `ShippingCalculator.surchargeOf` returns `0.20m` for `Zone.Remote`.
        2. `ShippingCalculatorTests` has a new test, which checks a parcel of 3 kilograms:
           - the base charge is 15.50
           - the surcharge is 3.10

        | Zone | Before | After |
        |------|-------:|------:|
        | Domestic | 15.50 | 15.50 |
        | Remote | 17.83 | **18.60** |

        ```csharp
        Zone.Remote => 0.20m,
        ```

        > The other zones are as they were.
        """;

    private static readonly ToolCallInfo writing = Events.Call("edit_file", $$"""{ "path": "{{calculatorTests}}" }""", "call-5-1");

    [AvaloniaTheory]
    [InlineData("light", 1180)]
    [InlineData("dark", 1180)]
    [InlineData("narrow", 440)]
    public Task Chat_Should_ShowEveryStepOfTheAgent_AndWhatItAsksTheUser(string look, double width) =>
        inWindowAsync(look, width, 1500, (window, view, chat) =>
        {
            work(chat);
            window.Capture(look + "-1-working");

            var turn = view.All<TurnView>().Should().ContainSingle().Subject;

            turn.Find<TextBlock>("Author").Text.Should().Be("You");
            turn.Find<TextBlock>("Time").Text.Should().Be(Wording.TimeOf(Events.Moment));
            turn.Find<SelectableTextBlock>("Message").Text.Should().Be("Parcels to the zone `Remote` cost too little. Raise the surcharge to 20 % and add a test for it.");
            turn.Find<TextBlock>("StepsTitle").Text.Should().Be("8 steps");
            turn.All<FormattedTextView>()[0].TextOf().Should().Be("I look at ShippingCalculator and its tests first, and then I change the surcharge.");

            // Each call says in one line what it does and what came of it, and the steps of verify_change stand below their call.
            var calls = turn.All<ToolCallView>();

            calls.Select(lineOf).Should().Equal(
                $"done: Read file, {calculator}",
                "done: Update plan, 1 of 3 steps done",
                $"done: Edit file, {calculator}, +1 -1, Approved by you, 1.4 s",
                "failed: Verify change, Shipping.slnx, Not verified: run_tests did not succeed. Fix the cause, and verify again., 12.1 s",
                "done: Build project, Shipping.slnx, 1 warning, 4.2 s",
                "failed: Run tests, Shipping.slnx, 1 of 6 tests failed, 7.9 s",
                "failed: Run command, git push origin main, The user denied running 'git push origin main'.",
                $"working: Edit file, {calculatorTests}");
            calls[3].All<ToolCallView>().Should().Equal(calls[4], calls[5]);

            // The plan, the change of a file and the failed tests are open. The user opens the others.
            calls.Where(call => call.All<ToolCallDetailsView>().Count == 1 && call != calls[3]).Should().Equal(calls[1], calls[2], calls[5]);
            calls[1].Find<ItemsControl>("Plan").TextOf().Should().Be("Read the calculator and its tests\nRaise the surcharge of the zone Remote to 20 %\nAdd a test and verify the change");
            changedLinesOf(calls[2]).Should().Equal("deleted: 21, -,         Zone.Remote => 0.15m,", "added: 21, +,         Zone.Remote => 0.20m,");
            calls[5].Find<ItemsControl>("Failures").TextOf().Should().Be(
                "Shipping.Tests.ShippingCalculatorTests.Charge_Should_AddTheSurcharge\nExpected calculator.Charge(3m, Zone.Remote) to be 17.83M, but found 18.60M.");

            turn.All<TextBlock>().Single(words => words.Text == "Model retried").Classes.Should().Contain("problem");

            // The request stands beside the conversation, with the change that it is about.
            var request = view.All<ApprovalView>().Should().ContainSingle().Subject;

            request.Find<TextBlock>("Title").Text.Should().Be("The agent asks for your approval: Edit file");
            request.Find<TextBlock>("Waits").Text.Should().Be($"Without an answer it counts as denied at {Wording.TimeOf(Events.Moment.AddMinutes(30))}.");
            request.Find<SelectableTextBlock>("Details").Text.Should().Be($"Apply 1 edit(s) to '{calculatorTests}'.");
            changedLinesOf(request).Should().HaveCount(8).And.OnlyContain(line => line.StartsWith("added: ", StringComparison.Ordinal));

            view.Find<TextBlock>("Activity").Text.Should().Be("Waiting for your approval.");
            view.Find<TextBlock>("ModelCalls").Text.Should().Be("Model calls 5");
            view.Find<TextBlock>("ToolCalls").Text.Should().Be("Tool calls 6");
            view.Find<TextBlock>("Denials").Text.Should().Be("Denied 1");
            view.Find<TextBlock>("Retries").Text.Should().Be("Retries 1");

            // What the user needs to answer is in the window, however narrow it is.
            Control[] needed = [request.Find<Button>("Approve"), request.Find<Button>("Deny"), view.Find<TextBox>("Message"), view.Find<Button>("Send"), view.Find<Button>("Stop")];

            needed.Select(control => window.AreaOf(control)).Should().OnlyContain(area => new Rect(window.ClientSize).Contains(area));

            return Task.CompletedTask;
        });

    [AvaloniaTheory]
    [InlineData("light", 1180)]
    [InlineData("dark", 1180)]
    [InlineData("narrow", 440)]
    public Task Chat_Should_ShowTheAnswerInItsForm_AndHowTheRunEnded(string look, double width) =>
        inWindowAsync(look, width, 1500, async (window, view, chat) =>
        {
            work(chat);
            finish(chat);
            window.Capture(look + "-2-answered");

            view.All<ApprovalView>().Should().BeEmpty();
            view.Find<WrapPanel>("Progress").IsVisible.Should().BeFalse();

            var turn = view.All<TurnView>().Should().ContainSingle().Subject;
            var blocks = turn.Find<FormattedTextView>("Answer").Children;

            blocks.Select(block => block.TextOf().Replace('\n', '|')).Should().Equal(
                "The surcharge of the zone Remote is 20 % now, and a test holds it.",
                "What changed",
                "1.|ShippingCalculator.surchargeOf returns 0.20m for Zone.Remote.",
                "2.|ShippingCalculatorTests has a new test, which checks a parcel of 3 kilograms:",
                "•|the base charge is 15.50",
                "•|the surcharge is 3.10",
                "Zone|Before|After|Domestic|15.50|15.50|Remote|17.83|18.60",
                "csharp|Zone.Remote => 0.20m,",
                "The other zones are as they were.");
            ((TextBlock)blocks[1]).FontSize.Should().BeGreaterThan(((TextBlock)blocks[0]).FontSize);
            blocks[4].Margin.Left.Should().BeGreaterThan(blocks[3].Margin.Left);
            blocks[7].All<SelectableTextBlock>().Should().ContainSingle().Which.Classes.Should().Contain("code");
            blocks[8].Classes.Should().Contain("quote");

            // The end of the run says how it went, and its details say the rest.
            turn.Find<TextBlock>("OutcomeTitle").Text.Should().Be("Succeeded after 6 iterations");
            turn.Find<TextBlock>("OutcomeTitle").Classes.Should().Contain("good");
            turn.Find<TextBlock>("OutcomeChanges").Text.Should().Be("2 files changed");
            turn.Find<TextBlock>("OutcomeCost").Text.Should().Be("Cost: 0.0068 USD");
            turn.All<StackPanel>("OutcomeDetails").Should().BeEmpty();

            window.Click(turn.Find<ToggleButton>("OutcomeOpener"));

            turn.Find<ItemsControl>("ChangedFiles").TextOf().Should().Be($"{calculator}\n{calculatorTests}");
            turn.Find<ItemsControl>("Usage").TextOf().Should().Contain("41,250");

            // The copy is what the model wrote, with the signs that give it its form.
            window.Click(turn.Find<Button>("Copy"));

            (await window.Clipboard!.TryGetTextAsync()).Should().Be(answer);
        });

    [AvaloniaTheory]
    [InlineData("light", 1180)]
    [InlineData("dark", 1180)]
    [InlineData("narrow", 440)]
    public Task Chat_Should_ShowAPersianConversationFromRightToLeft(string look, double width) =>
        inWindowAsync(look, width, 900, (window, view, chat) =>
        {
            work(chat);
            finish(chat);
            persian(chat);
            window.Capture(look + "-3-persian");

            var turns = view.All<TurnView>();
            var blocks = turns[1].Find<FormattedTextView>("Answer").Children;

            // The steps of the message before make room, and its answer stays.
            turns[0].All<ToolCallView>().Should().BeEmpty();
            turns[0].Find<FormattedTextView>("Answer").FlowDirection.Should().Be(FlowDirection.LeftToRight);

            turns[1].Find<SelectableTextBlock>("Message").FlowDirection.Should().Be(FlowDirection.RightToLeft);
            turns[1].Find<FormattedTextView>("Answer").FlowDirection.Should().Be(FlowDirection.RightToLeft);
            blocks.Take(4).SelectMany(block => block.GetSelfAndVisualDescendants().OfType<SelectableTextBlock>()).Select(words => words.FlowDirection)
                .Should().Equal(Enumerable.Repeat(FlowDirection.RightToLeft, 4));

            // Code is read from left to right, and so is an English paragraph, which stands on the side of the others.
            blocks[^2].FlowDirection.Should().Be(FlowDirection.LeftToRight);
            blocks[^2].TextOf().Should().Be("csharp\nvar charge = calculator.Charge(3m, Zone.Remote); // 18.60");
            blocks[^1].FlowDirection.Should().Be(FlowDirection.LeftToRight);
            ((TextBlock)blocks[^1]).TextAlignment.Should().Be(TextAlignment.End);

            // The box follows what the user writes.
            var message = view.Find<TextBox>("Message");

            message.FlowDirection.Should().Be(FlowDirection.LeftToRight);
            message.Text = "متد `Charge` را توضیح بده";
            message.FlowDirection.Should().Be(FlowDirection.RightToLeft);
            message.Text = "Explain the method `Charge`";
            message.FlowDirection.Should().Be(FlowDirection.LeftToRight);

            return Task.CompletedTask;
        });

    [AvaloniaFact]
    public Task Chat_Should_KeepTheEndInSight_UnlessTheUserReadsSomethingFurtherUp() =>
        inWindowAsync("scrolling", 900, 520, (window, view, chat) =>
        {
            var conversation = view.Find<ScrollViewer>("Conversation");
            var toEnd = view.Find<Button>("ToEnd");

            work(chat);
            chat.Apply(Events.Answered("approval-2", approved: true));

            hiddenBelow(conversation).Should().Be(0);
            toEnd.IsVisible.Should().BeFalse();

            // The user turns the wheel to read something, and what comes meanwhile does not take it away.
            window.MouseWheel(window.AreaOf(conversation).Center, new(0, 3));

            var hidden = hiddenBelow(conversation);
            var place = conversation.Offset.Y;

            hidden.Should().BePositive();
            toEnd.IsVisible.Should().BeTrue();

            finish(chat);

            hiddenBelow(conversation).Should().BeGreaterThan(hidden);
            conversation.Offset.Y.Should().Be(place);

            // One click leads back to the end, and the chat keeps it in sight from then on.
            window.Click(toEnd);

            hiddenBelow(conversation).Should().Be(0);
            toEnd.IsVisible.Should().BeFalse();

            persian(chat);

            hiddenBelow(conversation).Should().Be(0);
            toEnd.IsVisible.Should().BeFalse();

            return Task.CompletedTask;
        });

    [AvaloniaFact]
    public Task Chat_Should_LeaveInItsPlaceWhatTheUserOpens() =>
        inWindowAsync("opening", 900, 520, (window, view, chat) =>
        {
            work(chat);
            finish(chat);

            var opener = view.Find<ToggleButton>("OutcomeOpener");
            var place = window.AreaOf(opener).Top;

            window.Click(opener);

            // What was opened is below the line that the user clicked, and the end of the conversation is out of sight now.
            window.AreaOf(opener).Top.Should().Be(place);
            hiddenBelow(view.Find<ScrollViewer>("Conversation")).Should().BePositive();
            view.Find<Button>("ToEnd").IsVisible.Should().BeTrue();

            return Task.CompletedTask;
        });

    [AvaloniaFact]
    public Task Keyboard_Should_BringIntoSightWhatItReaches() =>
        inWindowAsync("keyboard", 900, 520, (window, view, chat) =>
        {
            var conversation = view.Find<ScrollViewer>("Conversation");

            work(chat);
            finish(chat);
            view.Find<TextBox>("Message").Focus();

            // From the message the key goes through the controls below it to the first text of the conversation.
            for (var presses = 0; presses < 20 && !(window.FocusManager!.GetFocusedElement() is Visual focused && conversation.IsVisualAncestorOf(focused)); presses++)
            {
                window.Press(PhysicalKey.Tab);
            }

            var reached = (Visual)window.FocusManager!.GetFocusedElement()!;

            conversation.IsVisualAncestorOf(reached).Should().BeTrue();
            window.AreaOf(conversation).Contains(window.AreaOf(reached)).Should().BeTrue();
            hiddenBelow(conversation).Should().BePositive();

            return Task.CompletedTask;
        });

    [AvaloniaFact]
    public Task Request_Should_KeepItsTwoAnswersInSight_HoweverLongTheChangeIs() =>
        inWindowAsync("long-request", 820, 420, (window, view, chat) =>
        {
            var lines = string.Join('\n', Enumerable.Range(1, 2_000).Select(number => $"+    // Line {number} of the file."));
            var asked = Events.Requested("approval-1", "write_file");

            chat.Apply(Events.Started("run-1"));
            chat.Apply(Events.CallStarted(Events.Call("write_file", $$"""{ "path": "{{calculator}}" }""")));
            chat.Apply(asked with { Approval = asked.Approval! with { Changes = [new(calculator, "added", 2_000, 0, "@@ -0,0 +1,2000 @@\n" + lines)] } });
            window.Capture("long-request");

            var request = view.All<ApprovalView>().Single();
            Button[] buttons = [request.Find<Button>("Approve"), request.Find<Button>("Deny")];
            var places = buttons.Select(button => window.AreaOf(button)).ToList();

            // The conversation and the message keep their room, and the change scrolls in the rest of it.
            view.Find<ItemsControl>("Approvals").Bounds.Height.Should().BeLessThanOrEqualTo(view.Bounds.Height * 0.55);
            view.Find<ScrollViewer>("Conversation").Bounds.Height.Should().BePositive();
            places.Should().OnlyContain(place => new Rect(window.ClientSize).Contains(place));
            changedLinesOf(request)[0].Should().Contain("Line 1 of the file.");

            // Only the lines in sight are made, so a long change is there at once.
            changedLinesOf(request).Should().HaveCountLessThan(100);

            var change = request.All<ScrollViewer>()[0];

            change.ScrollToEnd();

            changedLinesOf(request)[^1].Should().Contain("Line 2000 of the file.");
            hiddenBelow(change).Should().Be(0);
            buttons.Select(button => window.AreaOf(button)).Should().Equal(places);

            return Task.CompletedTask;
        });

    [AvaloniaFact]
    public Task Enter_Should_SendTheMessage_AndShiftEnterShouldBeginANewLine() =>
        inWindowAsync("writing", 900, 520, async (window, view, chat) =>
        {
            var message = view.Find<TextBox>("Message");

            // There is no session that a message could be sent to, and the key does not become a part of the message.
            await chat.DetachAsync();
            message.Focus();
            window.KeyTextInput("The first line");
            chat.SendCommand.CanExecute(null).Should().BeFalse();
            window.Press(PhysicalKey.Enter);
            message.Text.Should().Be("The first line");

            window.Press(PhysicalKey.Enter, RawInputModifiers.Shift);
            window.KeyTextInput("The second line");
            message.Text.Should().Be($"The first line{message.NewLine}The second line");
        });

    [AvaloniaFact]
    public Task Copy_Should_SayThatNothingWasCopied_WhenAnotherProgramHoldsTheClipboard() =>
        inWindowAsync("copying", 900, 520, async (window, view, chat) =>
        {
            work(chat);
            finish(chat);
            persian(chat);

            var conversation = view.Find<ScrollViewer>("Conversation");
            var turn = view.All<TurnView>()[0];
            var copy = turn.Find<Button>("Copy");
            var clipboard = Substitute.For<IClipboard>();

            clipboard.SetDataAsync(Arg.Any<IAsyncDataTransfer>()).ThrowsAsync(clipboardIsHeld());

            // The button is the last thing in sight, so what appears below it needs to come into sight.
            conversation.Offset += new Vector(0, window.AreaOf(copy).Bottom - window.AreaOf(conversation).Bottom);
            turn.All<TextBlock>("CopyProblem").Should().BeEmpty();

            await turn.CopyAsync(clipboard);

            var problem = turn.All<TextBlock>("CopyProblem").Should().ContainSingle().Subject;

            problem.Text.Should().Be("The answer was not copied. Another program may hold the clipboard at this moment. Try again.");
            problem.Classes.Should().Contain("problem");
            window.AreaOf(conversation).Contains(window.AreaOf(problem)).Should().BeTrue();
            window.AreaOf(view.Find<Button>("ToEnd")).Intersects(window.AreaOf(problem)).Should().BeFalse();
            window.Capture("copying");

            // The clipboard is free again, and the same button copies the answer.
            window.Click(copy);

            (await window.Clipboard!.TryGetTextAsync()).Should().Be(answer);
            turn.All<TextBlock>("CopyProblem").Should().BeEmpty();
        });

    [AvaloniaFact]
    public Task Copy_Should_SayNothingOfAnAttemptThatFailed_OnceTheUserTriesAgainOrTheAnswerWasCopied() =>
        inWindowAsync("copying-again", 900, 520, async (window, view, chat) =>
        {
            work(chat);
            finish(chat);

            TaskCompletionSource[] attempts = [new(), new(), new()];
            var turn = view.All<TurnView>().Single();
            var clipboard = Substitute.For<IClipboard>();

            clipboard.SetDataAsync(Arg.Any<IAsyncDataTransfer>()).Returns(attempts[0].Task, attempts[1].Task, attempts[2].Task);

            var first = turn.CopyAsync(clipboard);

            attempts[0].SetException(clipboardIsHeld());
            await first;
            turn.All<TextBlock>("CopyProblem").Should().ContainSingle();

            // The user clicks twice now, and only the last click finds the clipboard free.
            var second = turn.CopyAsync(clipboard);
            var third = turn.CopyAsync(clipboard);

            turn.All<TextBlock>("CopyProblem").Should().BeEmpty();

            attempts[1].SetException(clipboardIsHeld());
            await second;
            turn.All<TextBlock>("CopyProblem").Should().ContainSingle();

            attempts[2].SetResult();
            await third;
            turn.All<TextBlock>("CopyProblem").Should().BeEmpty();
        });

    [AvaloniaTheory]
    [InlineData("wide", 1180, 2, false)]
    [InlineData("smallest", 820, 2, false)]
    [InlineData("smallest-limited", 820, 5, true)]
    [InlineData("beside", 420, 2, true)]
    [InlineData("beside-limited", 420, 5, true)]
    public Task Settings_Should_BeReadInFull_HoweverNarrowTheChatIs(string look, double width, int limited, bool breaks) =>
        inWindowAsync("settings-" + look, width, 700, (window, view, chat) =>
        {
            work(chat);
            finish(chat);
            window.Capture("settings-" + look);

            var settings = view.Find<ContentControl>("Settings");
            Control[] row = [view.Find<ComboBox>("Permission"), view.Find<Button>("LimitsOpener"), view.Find<TextBlock>("Total"), view.Find<ToggleButton>("NewConversation")];
            var limits = "0.5 USD, 30 minutes" + (limited == 2 ? string.Empty : ", 100 model calls, 200 tool calls, 1000000 tokens");

            // The user reads how the agent asks before it changes something, and nothing covers or cuts it.
            settings.TextOf().Should().Be($"Approval: Manual\nLimits: {limits}");
            isShownInFull(window, row).Should().BeTrue();

            // The number of the messages and their cost stand on the other side, or below where there is no room for them.
            (window.AreaOf(row[3]).Top > window.AreaOf(row[1]).Bottom).Should().Be(breaks);

            // The limits open below the choices, and leave the other side where it is as long as there is room for both.
            window.Click(row[1]);
            window.Capture($"settings-{look}-open");
            isShownInFull(window, [.. row, .. settings.All<TextBox>(), settings.Find<Button>("Apply")]).Should().BeTrue();
            (window.AreaOf(row[3]).Top > window.AreaOf(row[1]).Bottom).Should().Be(width < 1_100);

            return Task.CompletedTask;
        }, limited);

    private static async Task inWindowAsync(string name, double width, double height, Func<Window, ChatView, ChatViewModel, Task> test, int limited = 2)
    {
        using QuietService service = new(limited);
        using AgentServiceClient client = new(new(ServiceProtocol.Version, new("http://127.0.0.1:9/"), "a-secret"), Events.OwnName, service);
        await using ChatViewModel chat = new(client, new(), _ => { });
        ChatView view = new() { DataContext = chat };
        Window window = new()
        {
            Width = width,
            Height = height,
            RequestedThemeVariant = name == "dark" ? ThemeVariant.Dark : ThemeVariant.Light,
            Content = view,
        };

        await window.ShowAsync(name, async () =>
        {
            await chat.AttachAsync(new("session-1", "/repositories/shipping", null, 0, []));
            await test(window, view, chat);
        });
    }

    // What Windows says about a clipboard that another program holds.
    private static Exception clipboardIsHeld() => Marshal.GetExceptionForHR(unchecked((int)0x800401D0))!;

    private static string lineOf(ToolCallView call) =>
        $"{call.All<Icon>("State")[0].Classes.Single(state => state is "working" or "done" or "failed")}: {call.All<ToggleButton>("Opener")[0].TextOf().Replace("\n", ", ")}";

    // The view of a difference uses the rows that went out of sight again, so their order is the one in which they stand.
    private static List<string> changedLinesOf(Visual view) =>
    [
        .. from row in view.All<Border>()
           from kind in row.Classes
           where kind is "added" or "deleted"
           orderby row.TranslatePoint(default, view)!.Value.Y
           select $"{kind}: {row.TextOf().Replace("\n", ", ")}"
    ];

    // Every control lies in the window, none covers another one, and no text needs more room than it has.
    private static bool isShownInFull(Window window, Control[] controls)
    {
        var areas = controls.Select(control => window.AreaOf(control)).ToList();

        return areas.TrueForAll(area => new Rect(window.ClientSize).Contains(area) && areas.Count(area.Intersects) == 1)
            && controls.SelectMany(control => control.GetSelfAndVisualDescendants().OfType<TextBlock>()).All(words => words.TextLayout.Width <= words.Bounds.Width + 1);
    }

    private static double hiddenBelow(ScrollViewer view)
    {
        Dispatcher.UIThread.RunJobs();

        return Math.Round(view.Extent.Height - view.Viewport.Height - view.Offset.Y);
    }

    private static void work(ChatViewModel chat)
    {
        var read = Events.Call("read_file", $$"""{ "path": "{{calculator}}" }""", "call-1-1");
        var plan = Events.Call("update_plan", """
            { "steps": [
                { "description": "Read the calculator and its tests", "status": "done" },
                { "description": "Raise the surcharge of the zone Remote to 20 %", "status": "in_progress" },
                { "description": "Add a test and verify the change", "status": "pending" }
            ] }
            """, "call-1-2");
        var edit = Events.Call("edit_file", $$"""{ "path": "{{calculator}}", "edits": [{ "old_text": "0.15m", "new_text": "0.20m" }] }""", "call-2-1");
        var verify = Events.Call("verify_change", """{ "target": "Shipping.slnx" }""", "call-3-1");
        var build = Events.Call("build_project", """{ "target": "Shipping.slnx" }""", "call-3-1.1") with { Parent = "call-3-1" };
        var test = Events.Call("run_tests", """{ "target": "Shipping.slnx" }""", "call-3-1.2") with { Parent = "call-3-1" };
        var push = Events.Call("run_command", """{ "command": "git push origin main" }""", "call-4-1");
        var request = Events.Requested("approval-2", "edit_file", Events.Moment.AddMinutes(30));

        chat.Apply(Events.Started("run-1", text: "Parcels to the zone `Remote` cost too little. Raise the surcharge to 20 % and add a test for it."));
        chat.Apply(Events.Reported("modelRequested", "The model is called."));
        chat.Apply(Events.Reported("modelCommented", "I look at `ShippingCalculator` and its tests first, and then I change the surcharge."));
        chat.Apply(Events.CallStarted(read));
        chat.Apply(Events.CallEnded(read with { Status = "succeeded", Result = "1: namespace Shipping;\n2:\n3: public sealed class ShippingCalculator" }));
        chat.Apply(Events.CallStarted(plan));
        chat.Apply(Events.CallEnded(plan with { Status = "succeeded", Result = "Plan updated:" }));
        chat.Apply(Events.CallStarted(edit));
        chat.Apply(Events.Requested("approval-1", "edit_file"));
        chat.Apply(Events.Answered("approval-1", approved: true));
        chat.Apply(Events.CallEnded(edit with { Status = "succeeded", Result = $"Applied 1 edit(s) to '{calculator}'.", Changes = [new(calculator, "modified", 1, 1, raised)] }, 1.4));
        chat.Apply(Events.CallStarted(verify));
        chat.Apply(Events.CallStarted(build));
        chat.Apply(Events.CallEnded(
            build with
            {
                Status = "succeeded",
                Result = "Build succeeded.\n    1 Warning(s)",
                Diagnostics = [new(calculator, 24, 9, "warning", "CS0168", "The variable 'rate' is declared but never used")],
            },
            4.2));
        chat.Apply(Events.CallStarted(test));
        chat.Apply(Events.CallEnded(
            test with
            {
                Status = "failed",
                Result = "Failed!  - Failed:     1, Passed:     5, Skipped:     0, Total:     6",
                Tests = new(6, 1, 0, [new("Shipping.Tests.ShippingCalculatorTests.Charge_Should_AddTheSurcharge", "Expected calculator.Charge(3m, Zone.Remote) to be 17.83M, but found 18.60M.")]),
            },
            7.9));
        chat.Apply(Events.CallEnded(verify with { Status = "failed", Result = "Not verified: run_tests did not succeed. Fix the cause, and verify again." }, 12.1));
        chat.Apply(Events.Reported("modelRetried", "Attempt 1 of the model call failed: GapGPT request failed with status 429. The call is tried again in 2 seconds."));
        chat.Apply(Events.CallStarted(push));
        chat.Apply(Events.CallEnded(push with { Status = "denied", Result = "The user denied running 'git push origin main'." }) with { Counts = new(5, 1, 6, 1) });
        chat.Apply(Events.CallStarted(writing));
        chat.Apply(request with
        {
            Approval = request.Approval! with
            {
                Details = $"Apply 1 edit(s) to '{calculatorTests}'.",
                Changes = [new(calculatorTests, "modified", 8, 0, tested)],
            },
        });
    }

    private static void finish(ChatViewModel chat)
    {
        chat.Apply(Events.Answered("approval-2", approved: true));
        chat.Apply(Events.CallEnded(writing with { Status = "succeeded", Result = $"Applied 1 edit(s) to '{calculatorTests}'.", Changes = [new(calculatorTests, "modified", 8, 0, tested)] }));
        chat.Apply(Events.Ended("run-1", new("succeeded", answer, 6, new(48.2, 31.5, 14.9, 12.1, 6, 1, 41_250, 1_830, TokensEstimated: false, 0.0068m, "USD", 7, 2))
        {
            ChangedFiles = [calculator, calculatorTests],
        }));
    }

    private static void persian(ChatViewModel chat)
    {
        chat.Apply(Events.Started("run-2", text: "کلاس ShippingCalculator در C# چه کار می‌کند؟ متد Charge() چه مقداری برمی‌گرداند؟"));
        chat.Apply(Events.Ended("run-2", new(
            "succeeded",
            """
            ## خلاصه

            کلاس `ShippingCalculator` هزینهٔ ارسال یک بسته را حساب می‌کند. متد `Charge()` دو مقدار می‌گیرد و یک عدد از نوع `decimal` برمی‌گرداند:

            - `weight` وزن بسته به کیلوگرم
            - `zone` منطقهٔ مقصد
            - `src/Shipping/ShippingCalculator.cs`

            | منطقه | ضریب |
            |---|---|
            | Domestic | بدون افزایش |
            | Remote | ۲۰ درصد |

            ```csharp
            var charge = calculator.Charge(3m, Zone.Remote); // 18.60
            ```

            This paragraph is in English, inside of a Persian answer.
            """,
            1,
            Events.UsageOf(0.0011m))
        {
            ChangedFiles = [],
        }));
    }

    /// <summary>
    /// A service whose session has settings and in which nothing happens by itself: the tests give the chat its events.
    /// </summary>
    /// <param name="limited">How many of the limits are set.</param>
    private sealed class QuietService(int limited) : HttpMessageHandler
    {
        private static readonly (string Name, double Value)[] limits =
        [
            ("maxCost", 0.5),
            ("maxDurationSeconds", 1_800),
            ("maxModelCalls", 100),
            ("maxToolCalls", 200),
            ("maxTotalTokens", 1_000_000),
        ];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.AbsolutePath.EndsWith("/events", StringComparison.Ordinal))
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }

            JsonObject settings = new()
            {
                ["permissions"] = new JsonObject { ["mode"] = "default" },
                ["limits"] = new JsonObject(limits.Take(limited).Select(limit => KeyValuePair.Create<string, JsonNode?>(limit.Name, limit.Value))),
            };

            return new(HttpStatusCode.OK) { Content = JsonContent.Create(new SettingsInfo([], [], settings, null), options: ServiceProtocol.Json) };
        }
    }
}
