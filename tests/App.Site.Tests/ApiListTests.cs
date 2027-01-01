using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using App.Web.Description;
using App.Web.Json;
using Architecture.Tests;
using Engine.Contracts.Commands;
using Engine.Contracts.Queries;
using Engine.Runtime;
using Modules.Clothing.Sample;

namespace App.Site.Tests;

public sealed class ApiListTests
{
    private const string ApiFile = "docs/api/v1.json";
    private static readonly JsonSerializerOptions Indented = new(ApiJson.Options) { WriteIndented = true };

    [Fact]
    public async Task Every_command_and_query_of_the_engine_and_its_modules_has_an_address()
    {
        await using var node = await TestNode.StartAsync(new ClothingModule());
        using var screen = node.AddScreen();
        var described = await screen.Http.GetFromJsonAsync<JsonObject>("/v1/openapi.json", TestContext.Current.CancellationToken);
        var addresses = ((JsonObject)described!["paths"]!).Select(p => p.Key).ToArray();

        // Settings from the cloud and answers of the tax authority and of printers, and licences are saved by the program itself. The others only exist in the cloud, and customers have no address of the engine. None may have an address here.
        string[] missing = ["/v1/queries/ListSites", "/v1/queries/CompareSites", "/v1/queries/ListOwnerQuestions", "/v1/queries/ReadSampleReceipt", "/v1/queries/ReadNight", "/v1/queries/ReadSupport", "/v1/queries/ReadConnection", "/v1/queries/ReadStatement", "/v1/queries/ReadSettlements", "/v1/queries/ReadMissingMoney", .. new[] { "ReceiveSettings", "ContinueSite", "RenewAccess", "RecoverRecords", "StartTaxRequest", "RecordTaxResult", "RecordJobState", "RegisterBusiness", "AddSite", "GiveConnectionCode", "ConnectComputer", "ChangeLicence", "InviteFirstOwner", "InviteOwner", "JoinOnline", "SignInOnline", "CopyReceipt", "AllowSupport", "EndSupport", "VisitBusiness", "EnterSettlement", "ImportSettlements", "SaveSettlementTerms", "MatchSettlement", "UndoSettlementMatch", "SetSettlementAside", "BringSettlementBack", "RequestOrder", "RequestChoices", "CallStaff", "EndCalls", "WithdrawRequest", "AnswerRequests", "AnswerOwnerQuestion", "ReceiveRequests", "ReceiveLicence" }.Select(n => $"/v1/commands/{n}")];
        var all = Find(typeof(ICommand<>), "commands").Concat(Find(typeof(IQuery<>), "queries")).ToArray();
        Assert.Subset(all.ToHashSet(), missing.ToHashSet());
        var expected = all.Except(missing).Concat(["/v1/commands/SavePrinters", "/v1/commands/PrintTestPage", "/v1/queries/ReadPrinters", "/v1/queries/DrawSampleReceipt", "/v1/queries/ListLocalPrinters", "/v1/queries/FindPrinters", "/v1/commands/ShareOverNetwork", "/v1/queries/ReadSharing", "/v1/queries/ReadTestDatabase", "/v1/commands/OpenTestDatabase", "/v1/commands/MakeBackup", "/v1/commands/RenewLicence", "/v1/queries/ReadSupportReport"]).ToArray();
        Assert.Contains("/v1/commands/clothing.SaveVariant", expected);
        Assert.Equal(expected.Order(), addresses.Where(a => a.Contains("/commands/", StringComparison.Ordinal) || a.Contains("/queries/", StringComparison.Ordinal)).Order());

        // Each one is really there, and none lets a stranger in.
        foreach (var address in expected)
        {
            using var answer = await screen.Http.PostAsJsonAsync(address, new { }, TestContext.Current.CancellationToken);
            Assert.Equal("request.header-missing", (await Screen.RefusalAsync(answer)).Code.Replace("request.too-many", "request.header-missing", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void The_api_file_matches_the_program()
    {
        var expected = ApiDescription.Create(SiteNode.DescribeOperations()).ToJsonString(Indented) + "\n";
        Assert.True(
            Repository.Read(ApiFile) == expected,
            $"{ApiFile} is old. If the change does not break older programs, write it again: App.Site --write-api-file {ApiFile}");
    }

    [Fact]
    public void Every_address_has_a_version_and_every_reference_can_be_followed()
    {
        var file = JsonNode.Parse(Repository.Read(ApiFile))!;
        Assert.All((JsonObject)file["paths"]!, p => Assert.StartsWith("/v1/", p.Key, StringComparison.Ordinal));
        Assert.All(FindReferences(file), r => Assert.Equal("#/components/schemas/Refusal", r));
    }

    [Fact]
    public void Money_and_secrets_are_described_as_text()
    {
        var item = JsonNode.Parse(Repository.Read(ApiFile))!["paths"]!["/v1/queries/FindItems"]!["post"]!["responses"]!["200"]!;
        Assert.Contains("\"price\":{\"type\":\"string\",\"pattern\"", item.ToJsonString(), StringComparison.Ordinal);
        var signIn = JsonNode.Parse(Repository.Read(ApiFile))!["paths"]!["/v1/commands/SignIn"]!["post"]!;
        Assert.Contains("\"pin\":{\"type\":\"string\"}", signIn["requestBody"]!.ToJsonString(), StringComparison.Ordinal);
        Assert.Contains("\"code\":{\"type\":[\"string\",\"null\"]}", signIn["responses"]!.ToJsonString(), StringComparison.Ordinal);
    }

    private static IEnumerable<string> Find(Type kind, string folder) =>
        new[] { typeof(IEngine).Assembly, typeof(EngineHandlers).Assembly, typeof(ClothingModule).Assembly }.SelectMany(a => a.GetTypes())
            .Where(t => t.IsClass && t.GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == kind))
            .Select(t => $"/v1/{folder}/{(t.Assembly == typeof(ClothingModule).Assembly ? "clothing." : string.Empty)}{t.Name}");

    private static IEnumerable<string> FindReferences(JsonNode? node) => node switch
    {
        JsonObject one => one.SelectMany(p => p.Key == "$ref" ? [$"{p.Value}"] : FindReferences(p.Value)),
        JsonArray many => many.SelectMany(FindReferences),
        _ => [],
    };
}
