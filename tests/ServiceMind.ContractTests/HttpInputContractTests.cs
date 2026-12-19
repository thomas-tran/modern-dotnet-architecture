using System.Text.Json;
using System.Text.Json.Nodes;
using ServiceMind.Demo;

namespace ServiceMind.ContractTests;

/// <summary>
/// Request bodies accepted by the onboarding API and the candidate it returns. Minimal APIs bind them with the web
/// JSON defaults, so the property names below are what the React workspace and the acceptance scripts send.
/// </summary>
public sealed class HttpInputContractTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private static readonly object[] Examples =
    [
        new IntakeInput("P12", "Inventory database for seven days and team onboarding."),
        new TermsInput(1, 3, false),
        new RevisionInput(2),
        new GrantInput(true),
        new ToolInput("P12"),
        new ChallengeInput("3f1c0e8a6b4d4f2a9c7e5b3a1d0f8e6c"),
        new EvidenceInput("3f1c0e8a6b4d4f2a9c7e5b3a1d0f8e6c", "eyJhbGciOiJFUzI1NiJ9.e30.c2ln~"),
        new ControlInput(true, false, false, true),
        new Candidate(7, "rules", "The ticket names seven days.")
    ];

    [Fact]
    public void Request_bodies_keep_their_web_json_shape()
    {
        var shapes = new JsonObject();
        foreach (var example in Examples)
        {
            var type = example.GetType();
            shapes[type.Name] = new JsonObject
            {
                ["properties"] = new JsonObject(type.GetProperties()
                    .Select(property => KeyValuePair.Create(JsonNamingPolicy.CamelCase.ConvertName(property.Name),
                        (JsonNode?)Describe(property.PropertyType)))),
                ["example"] = JsonSerializer.SerializeToNode(example, type, Web)
            };
        }

        Snapshot.Matches("http-inputs", shapes);
    }

    [Fact]
    public void Recorded_examples_still_bind()
    {
        var recorded = JsonNode.Parse(File.ReadAllText(Path.Combine(Snapshot.Directory, "http-inputs.json")))!.AsObject();
        foreach (var example in Examples)
        {
            var json = recorded[example.GetType().Name]!["example"]!.ToJsonString();
            Assert.Equal(example, JsonSerializer.Deserialize(json, example.GetType(), Web));
        }
    }

    private static string Describe(Type type) =>
        Nullable.GetUnderlyingType(type) is { } inner ? Describe(inner) + "?" : type.Name;
}
