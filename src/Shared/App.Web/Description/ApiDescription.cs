using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using App.Web.Answers;
using App.Web.Identity;
using App.Web.Json;
using App.Web.Operations;
using Engine.Contracts.Events;
using Engine.Contracts.Modules;
using Engine.Contracts.Security;
using Engine.Core.Amounts;
using Engine.Core.Taxes;
using Engine.Runtime.Json;

namespace App.Web.Description;

/// <summary>Writes the OpenAPI file from the operations themselves, so it always matches the program.</summary>
public static class ApiDescription
{
    private static readonly JsonSchemaExporterOptions Exporter = new() { TreatNullObliviousAsNonNullable = true, TransformSchemaNode = Describe };

    /// <summary>Creates the description.</summary>
    /// <param name="operations">What the API offers.</param>
    /// <returns>An OpenAPI 3.1 document.</returns>
    public static JsonObject Create(IReadOnlyList<Operation> operations)
    {
        var paths = new JsonObject();
        foreach (var operation in operations) paths[operation.Path] = new JsonObject { ["post"] = Describe(operation) };
        paths["/v1/pages/{next}"] = Get(
            "The next part of a long list.", new JsonObject(), [Parameter("next", "path", isRequired: true)]);
        paths["/v1/changes"] = Get(
            "What changed after a number. With the header Accept: text/event-stream it stays open and sends each change as it happens. The event closing means that this sandbox is being turned off.",
            Schema(typeof(ChangeList)), [Parameter("after", "query", isRequired: false)]);
        paths["/v1/site"] = Get("What a device needs before anyone is signed in.", Schema(typeof(SiteInfo)), [Parameter("language", "query", isRequired: false)], ProofNeeded.DeviceAlone);
        return new JsonObject
        {
            ["openapi"] = "3.1.0",
            ["info"] = new JsonObject
            {
                ["title"] = "Business engine",
                ["version"] = $"1.{EngineVersion.Current}",
                ["description"] = "Amounts and quantities are text. Lists have at most 200 entries; ask for /v1/pages/{next} until next is null.",
            },
            ["paths"] = paths,
            ["components"] = new JsonObject { ["schemas"] = new JsonObject { ["Refusal"] = Schema(typeof(Refusal)) } },
        };
    }

    private static JsonObject Describe(Operation operation) => new()
    {
        ["operationId"] = operation.Name,
        ["tags"] = new JsonArray(operation.IsCommand ? "commands" : "queries"),
        ["parameters"] = Headers(operation.Proof, operation.IsCommand),
        ["requestBody"] = new JsonObject { ["required"] = true, ["content"] = Content(Schema(operation.InputType)) },
        ["responses"] = Responses(Schema(operation.ResultType)),
    };

    private static JsonObject Get(string summary, JsonNode result, JsonNode[] parameters, ProofNeeded proof = ProofNeeded.Person)
    {
        var all = Headers(proof, isCommand: false);
        foreach (var parameter in parameters) all.Add(parameter);
        return new JsonObject { ["get"] = new JsonObject { ["summary"] = summary, ["parameters"] = all, ["responses"] = Responses(result) } };
    }

    private static JsonArray Headers(ProofNeeded proof, bool isCommand)
    {
        string[] names =
        [
            RequestHeaders.BusinessId, RequestHeaders.SiteId, RequestHeaders.DeviceId,
            .. proof is ProofNeeded.Person or ProofNeeded.Device or ProofNeeded.DeviceAlone ? [RequestHeaders.DeviceKey] : Array.Empty<string>(),
            .. proof switch
            {
                ProofNeeded.Person => [RequestHeaders.SignInCode],
                ProofNeeded.Nothing or ProofNeeded.DeviceAlone => [],
                _ => new[] { RequestHeaders.UserId },
            },
            .. isCommand ? [RequestHeaders.CommandId] : Array.Empty<string>(),
        ];
        return [.. names.Select(n => Parameter(n, "header", isRequired: true))];
    }

    private static JsonObject Parameter(string name, string place, bool isRequired) => new()
    {
        ["name"] = name,
        ["in"] = place,
        ["required"] = isRequired,
        ["schema"] = new JsonObject { ["type"] = "string" },
    };

    private static JsonObject Responses(JsonNode result) => new()
    {
        ["200"] = new JsonObject
        {
            ["description"] = "Done.",
            ["content"] = Content(new JsonObject
            {
                ["type"] = "object",
                ["properties"] = new JsonObject { ["result"] = result, ["next"] = new JsonObject { ["type"] = new JsonArray("string", "null") } },
            }),
        },
        ["default"] = new JsonObject
        {
            ["description"] = "Refused, or failed.",
            ["content"] = Content(new JsonObject { ["$ref"] = "#/components/schemas/Refusal" }),
        },
    };

    private static JsonObject Content(JsonNode schema) => new() { ["application/json"] = new JsonObject { ["schema"] = schema } };

    private static JsonNode Schema(Type type)
    {
        var schema = ApiJson.Options.GetJsonSchemaAsNode(type, Exporter);
        WriteOut(schema, schema);
        return schema;
    }

    /// <summary>The exporter describes a list once and then points to it from its own beginning, which is another place in this file.</summary>
    private static void WriteOut(JsonNode? node, JsonNode schema)
    {
        if (node is JsonArray list)
        {
            foreach (var item in list) WriteOut(item, schema);
        }

        if (node is not JsonObject parent) return;
        foreach (var name in parent.Select(p => p.Key).ToArray())
        {
            if (parent[name] is JsonObject child && child["$ref"] is JsonValue place) parent[name] = Find($"{place}", schema).DeepClone();
            WriteOut(parent[name], schema);
        }
    }

    private static JsonNode Find(string place, JsonNode schema) =>
        place.Split('/').Skip(1).Aggregate(schema, (node, part) => node is JsonArray list ? list[int.Parse(part, CultureInfo.InvariantCulture)]! : node[part]!);

    /// <summary>The exporter cannot look into our own converters, so their results are described here.</summary>
    private static JsonNode Describe(JsonSchemaExporterContext context, JsonNode schema)
    {
        var type = Nullable.GetUnderlyingType(context.TypeInfo.Type) ?? context.TypeInfo.Type;
        if (type == typeof(SignInResult) && context.TypeInfo.Options == ApiJson.Options) return EngineJson.Options.GetJsonSchemaAsNode(type, Exporter);
        var isNumber = type == typeof(decimal) || type == typeof(Money) || type == typeof(Quantity) || type == typeof(TaxRate);
        if (!isNumber && type != typeof(SecretText)) return schema;

        var isNullable = type != context.TypeInfo.Type || context.PropertyInfo is { IsGetNullable: true };
        var text = new JsonObject { ["type"] = isNullable ? new JsonArray("string", "null") : "string" };
        if (isNumber) text["pattern"] = @"^-?\d+(\.\d+)?$";
        return text;
    }
}
