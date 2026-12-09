using MTPR.Agent.ProviderSimulator.Models;
using MTPR.Agent.ProviderSimulator.Protocols;

namespace MTPR.Agent.ProviderSimulator.Hosting;

/// <summary>
/// What the simulator delivers to the caller of an exchange.
/// </summary>
/// <param name="Exchange">The exchange as it is stored with its answer.</param>
/// <param name="Answer">The answer as its source gave it.</param>
/// <param name="Completion">The text, the reason of its end and the usage as the caller gets them.</param>
internal sealed record Delivery(Exchange Exchange, SimulatedAnswer Answer, Completion Completion);
