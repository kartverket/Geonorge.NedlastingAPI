

public class PolicyDefinition
{
    public string Name { get; set; }
    public Guid Id { get; set; }
    public string Endpoint { get; set; }
    public List<string> DataLists { get; set; }
}

public class MetadataPolicy
{
    public Guid MetadataId { get; set; }
    public List<PolicyDefinition> Policies { get; set; }
}


public interface IYaatPolicyService
{
    public MetadataPolicy GetMetadataPolicy(Guid metadataId);
    public MetadataPolicy GetMetadataPolicy(string metadataId);
}




public class YaatPolicyService : IYaatPolicyService
{
    private static Dictionary<Guid, MetadataPolicy> MockedPolicies = new Dictionary<Guid, MetadataPolicy>()
    {
        {
            Guid.Parse("8252baea-5bad-428b-8f18-fe236fa4ced6"),
            new MetadataPolicy
            {
                MetadataId = Guid.Parse("8252baea-5bad-428b-8f18-fe236fa4ced6"),
                Policies = new List<PolicyDefinition>
                {
                    new PolicyDefinition
                    {
                        Name = "orgnumberCheck",
                        Id = Guid.Parse("d38aaafe-6036-4823-afcf-79f570c4c33c"),
                        Endpoint = "organization_check/allow",
                        DataLists = new List<string> { "norge-digitalt" }
                    }
                }
            }
        }
    };
    public MetadataPolicy GetMetadataPolicy(Guid metadataId)
    {
        return GetMetadataPolicy(metadataId.ToString());
    }

    public MetadataPolicy GetMetadataPolicy(string metadataId)
    {
        var metadataGuid = Guid.Parse(metadataId);

        if (MockedPolicies.TryGetValue(metadataGuid, out MetadataPolicy? value))
        {
            return value;
        }

        return new MetadataPolicy
        {
            MetadataId = metadataGuid,
            Policies = new List<PolicyDefinition>()
        };
    }
}