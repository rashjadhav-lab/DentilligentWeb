namespace ClientPortal.Tests.Infrastructure;

/// <summary>
/// API tests share the seeded test emails. Issuing a code invalidates earlier codes for that mailbox
/// (correct production behaviour), so these tests run one at a time.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class ApiCollection
{
    public const string Name = "api";
}
