namespace MTPR.Agent.ProviderSimulator.Protocols;

/// <summary>
/// A call of a tool in an answer, as a protocol writes it in its native form.
/// </summary>
/// <param name="Id">The identifier of the call.</param>
/// <param name="Name">The name of the tool.</param>
/// <param name="Arguments">The arguments as the model wrote them: the text of a JSON object, unless the call cannot be read.</param>
internal sealed record CompletionCall(string Id, string Name, string Arguments);
