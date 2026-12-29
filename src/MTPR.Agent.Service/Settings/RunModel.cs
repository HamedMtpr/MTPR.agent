using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Security;

namespace MTPR.Agent.Service.Settings;

/// <summary>
/// The model of a run, and who answers it: a conversation whose next message goes to another service goes on with a digest of the messages before.
/// </summary>
/// <param name="Model">The model.</param>
/// <param name="Service">The name and the address of the provider.</param>
/// <param name="Provider">The provider, its address and its key when the model was created, which it works with also after a client changed them.</param>
/// <param name="Redactor">Knows the keys that the service held then. A key that a client replaced or removed meanwhile is still a secret.</param>
internal sealed record RunModel(ILanguageModel Model, string Service, ProviderState Provider, SecretRedactor Redactor);
