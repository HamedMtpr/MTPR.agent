namespace MTPR.Agent.Core.Models.Coding;

/// <summary>
/// Tells one test of a workspace from every other one, in every run of the tests. The name that a test runner displays cannot do that: a runner
/// cuts long arguments off, and an author can give two tests one name. Two results belong to one test exactly when all parts are equal.
/// </summary>
/// <param name="Assembly">
/// The path of the test assembly relative to the workspace, with '/' between the names. It tells the projects of a solution apart, and the target
/// frameworks of a project.
/// </param>
/// <param name="Method">The test method behind the full name of its class.</param>
/// <param name="Name">The name that the test runner displays.</param>
/// <param name="Case">
/// The identifier that the test framework gives to one case of the method. It is empty when the method is the test, and when the framework tells
/// the cases of the method apart by their names alone.
/// </param>
public sealed record TestIdentity(string Assembly, string Method, string Name, string Case);
