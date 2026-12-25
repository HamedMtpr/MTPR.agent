using System.Diagnostics.CodeAnalysis;

// The views hold no logic: what the application shows and does lies in the view models of MTPR.Agent.Presentation, which the tests cover
// completely. The views are checked by the tests on the headless platform, which open them and read what they show.
[assembly: ExcludeFromCodeCoverage(Justification = "The views of the desktop application hold no logic; the view models that they show are covered completely.")]
