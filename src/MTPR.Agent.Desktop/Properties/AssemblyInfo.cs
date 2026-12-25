using System.Diagnostics.CodeAnalysis;

// The views hold what only a view can know: how a text is drawn, what a key does, and where the chat is scrolled to. What the application
// shows and does lies in the view models of MTPR.Agent.Presentation, which the tests cover completely. The tests on the headless platform
// open the views, work with them as a user does, and read what they show.
[assembly: ExcludeFromCodeCoverage(Justification = "The views decide how something is shown and not what; the view models that they show are covered completely.")]
