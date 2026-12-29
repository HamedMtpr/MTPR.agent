using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MTPR.Agent.Desktop.Views;

namespace MTPR.Agent.Desktop.Tests;

/// <summary>
/// What a test does with a window as a user does: it finds what the window shows, clicks, waits, and takes a picture.
/// </summary>
internal static class Screen
{
    /// <summary>
    /// How long a test waits for something before it fails.
    /// </summary>
    public static readonly TimeSpan LongestWait = TimeSpan.FromMinutes(3);

    // The frames that a window is given to show what a click would hit.
    private const int frames = 5;

    /// <summary>
    /// Finds the control with a name among everything that a part of the window shows.
    /// </summary>
    public static T Find<T>(this Visual root, string name)
        where T : Control
    {
        Dispatcher.UIThread.RunJobs();

        return root.GetVisualDescendants().OfType<T>().Single(control => control.Name == name);
    }

    /// <summary>
    /// Finds the buttons with a caption among everything that a part of the window shows.
    /// </summary>
    public static List<Button> Buttons(this Visual root, string caption)
    {
        Dispatcher.UIThread.RunJobs();

        return [.. root.GetVisualDescendants().OfType<Button>().Where(button => Equals(button.Content, caption))];
    }

    /// <summary>
    /// Finds the controls of a type among everything that a part of the window shows, the first one first.
    /// </summary>
    /// <param name="root">The part of the window.</param>
    /// <param name="name">The name of the controls; <see langword="null"/> for every name.</param>
    public static List<T> All<T>(this Visual root, string? name = null)
        where T : Control
    {
        Dispatcher.UIThread.RunJobs();

        return [.. root.GetVisualDescendants().OfType<T>().Where(control => control.IsEffectivelyVisible && (name is null || control.Name == name))];
    }

    /// <summary>
    /// Reads what a part of the window shows. Each text stands on a line of its own.
    /// </summary>
    public static string TextOf(this Visual root)
    {
        Dispatcher.UIThread.RunJobs();

        var texts = from block in root.GetSelfAndVisualDescendants().OfType<TextBlock>()
                    where block.IsEffectivelyVisible
                    select block.Inlines is { Count: > 0 } inlines ? inlines.Text : block.Text;

        return string.Join('\n', texts.Where(text => !string.IsNullOrEmpty(text)));
    }

    /// <summary>
    /// Gets where a control lies in the window.
    /// </summary>
    public static Rect AreaOf(this Window window, Visual control)
    {
        Dispatcher.UIThread.RunJobs();

        return new Rect(control.Bounds.Size).TransformToAABB(control.TransformToVisual(window)!.Value);
    }

    /// <summary>
    /// Presses a key. The control that has the focus gets it.
    /// </summary>
    public static void Press(this Window window, PhysicalKey key, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        window.KeyPressQwerty(key, modifiers);
        window.KeyReleaseQwerty(key, modifiers);
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>
    /// Clicks a control in its middle, with the mouse, as a user does who first scrolls it into sight.
    /// </summary>
    public static void Click(this Window window, Control control)
    {
        Dispatcher.UIThread.RunJobs();
        control.BringIntoView();
        Dispatcher.UIThread.RunJobs();

        var middle = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)
            ?? throw new InvalidOperationException($"The control {control.Name} is not in the window.");

        // What a click hits is read from the window as it was drawn last, and a window that was shown or scrolled a moment ago
        // needs more than one frame for that. A click that would still land on something else says so at once, and not by a wait
        // that never ends.
        Visual? hit = null;

        for (var frame = 1; frame <= frames && !isOn(control, hit); frame++)
        {
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
            hit = window.InputHitTest(middle) as Visual;
        }

        if (!isOn(control, hit))
        {
            var scroll = control.FindAncestorOfType<ScrollViewer>();

            throw new InvalidOperationException(
                $"The {control.GetType().Name} '{control.Name}' cannot be clicked at {middle} in a window of {window.ClientSize}: "
                + $"it is covered or out of sight, and a click there would hit {hit?.GetType().Name ?? "nothing"} '{(hit as Control)?.Name}'. "
                + $"The control is {(control.IsEffectivelyEnabled ? "enabled" : "disabled")} and {(control.IsEffectivelyVisible ? "visible" : "hidden")}, "
                + $"with the bounds {control.Bounds}; its scroll viewer shows {scroll?.Viewport} of {scroll?.Extent} at {scroll?.Offset}.");
        }

        window.MouseDown(middle, MouseButton.Left);
        window.MouseUp(middle, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>
    /// Clicks where a field lies and writes, as a user does who does not look whether the field takes it.
    /// </summary>
    /// <returns>Whether the field took it.</returns>
    public static bool TryWrite(this Window window, TextBox field, string text)
    {
        var before = field.Text;
        var middle = window.AreaOf(field).Center;

        window.MouseDown(middle, MouseButton.Left);
        window.MouseUp(middle, MouseButton.Left);
        window.KeyTextInput(text);
        Dispatcher.UIThread.RunJobs();

        return field.Text != before;
    }

    private static bool isOn(Control control, Visual? hit) => hit is not null && (hit == control || control.IsVisualAncestorOf(hit));

    /// <summary>
    /// Waits until the window shows what the test expects.
    /// </summary>
    public static async Task UntilAsync(Func<bool> shown, string what)
    {
        var waited = Stopwatch.StartNew();

        while (!shown())
        {
            if (waited.Elapsed > LongestWait)
            {
                throw new TimeoutException($"The window did not show in time: {what}.");
            }

            await Task.Delay(TimeSpan.FromMilliseconds(20), TestContext.Current.CancellationToken);
        }

        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>
    /// Waits until a window asks the user a question.
    /// </summary>
    /// <param name="window">The window.</param>
    /// <param name="what">What the question is about.</param>
    /// <returns>The window of the question.</returns>
    public static async Task<ConfirmWindow> QuestionAsync(this Window window, string what)
    {
        await UntilAsync(() => questionsOf(window).Count > 0, what);

        return questionsOf(window).Single();
    }

    /// <summary>
    /// Answers a question of a window with one of its buttons, and waits until the question is gone.
    /// </summary>
    public static async Task AnswerAsync(this ConfirmWindow question, string button)
    {
        question.Click(question.Find<Button>(button));
        await UntilAsync(() => !question.IsVisible, $"the answer '{button}'");
    }

    /// <summary>
    /// Takes a picture of the window, when the tests are asked for pictures.
    /// </summary>
    public static void Capture(this Window window, string name)
    {
        if (TestApplication.Pictures is not { } pictures)
        {
            return;
        }

        Dispatcher.UIThread.RunJobs();
        Directory.CreateDirectory(pictures);
        window.CaptureRenderedFrame()!.Save(Path.Combine(pictures, name + ".png"), PngBitmapEncoderOptions.Default);
    }

    /// <summary>
    /// Shows a window while a test works with it, and closes it afterwards as a user closes it. The test waits until the window is gone,
    /// which is after the application left the agent service. When the test fails, a picture shows what the window showed then, and every
    /// question is answered with yes, so that no service outlives a failed test.
    /// </summary>
    /// <param name="window">The window.</param>
    /// <param name="name">The name of the picture of a failure.</param>
    /// <param name="test">What the test does with the window.</param>
    public static async Task ShowAsync(this Window window, string name, Func<Task> test)
    {
        TaskCompletionSource closed = new();

        window.Closed += (_, _) => closed.TrySetResult();
        window.Show();

        try
        {
            await test();
        }
        catch
        {
            window.Capture("failed-" + name);
            await closeAnywayAsync(window, closed.Task);

            throw;
        }

        // A test that closed the window itself, as a user does, left nothing to close.
        if (!closed.Task.IsCompleted)
        {
            window.Close();
            await closed.Task.WaitAsync(LongestWait, CancellationToken.None);
        }
    }

    private static List<ConfirmWindow> questionsOf(Window window) => [.. window.OwnedWindows.OfType<ConfirmWindow>()];

    private static async Task closeAnywayAsync(Window window, Task closed)
    {
        var waited = Stopwatch.StartNew();

        // A question can be open already, and the application can ask more than one, so the window is asked to close again after each of them.
        while (!closed.IsCompleted && waited.Elapsed < LongestWait)
        {
            questionsOf(window).ForEach(question => question.Close(true));
            window.Close();
            await Task.Delay(TimeSpan.FromMilliseconds(20), CancellationToken.None);
        }
    }
}
