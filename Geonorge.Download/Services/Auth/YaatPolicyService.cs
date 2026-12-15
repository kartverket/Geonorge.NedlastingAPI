

public class PolicyDefinition
{
    public string Name { get; set; }
    public Guid Id { get; set; }
    public string Path { get; set; }
    public List<PolicyDataList> DataLists { get; set; }
}

public class PolicyDataList
{
    public string Name { get; set; }
    public Guid id { get; set; }
    public List<string> Entries { get; set; }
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
    public MetadataPolicy GetMetadataPolicy(Guid metadataId)
    {
        return GetMetadataPolicy(metadataId.ToString());
    }

    public MetadataPolicy GetMetadataPolicy(string metadataId)
    {
        var metadataGuid = Guid.Parse(metadataId);

        const string DYRKBAR_JORD_ID = "8252baea-5bad-428b-8f18-fe236fa4ced6";
        const string POLICY_ID = "d38aaafe-6036-4823-afcf-79f570c4c33c"; //Random surr
        const string VAARLIG_RELEVANT_TIGER_ORG_ID = "314246756";
        if (metadataGuid.ToString() == DYRKBAR_JORD_ID)
        {
            var policies = new List<PolicyDefinition>
            {
                new PolicyDefinition
                {
                    Name = "orgnumberCheck",
                    Id = Guid.Parse(POLICY_ID),
                    Path = "/check-orgnumber-claim",
                    DataLists = new List<PolicyDataList>()
                    {
                        new PolicyDataList
                        {
                            Name = "Norge Digitalt Medlemmer",
                            id = Guid.Parse("ba7a0cee-a722-41d0-91d8-3f60e72cddf2"), //Annen bare surre id
                            Entries = new List<string>()
                            {
                                VAARLIG_RELEVANT_TIGER_ORG_ID
                            }
                        }
                    }
                }
            };
            return new MetadataPolicy
            {
                MetadataId = metadataGuid,
                Policies = policies
            };
        }
        return new MetadataPolicy
        {
            MetadataId = metadataGuid,
            Policies = new List<PolicyDefinition>()
        };
        // Implement the logic to retrieve the metadata policy based on the metadataId
        // throw new NotImplementedException();
    }
}