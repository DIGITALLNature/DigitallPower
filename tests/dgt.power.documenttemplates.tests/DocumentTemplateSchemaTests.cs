// Copyright (c) DIGITALL Nature. All rights reserved

using System.Text.Json;
using System.Text.Json.Nodes;
using dgt.power.documenttemplates.Configuration;
using Json.Schema;

namespace dgt.power.documenttemplates.tests;

public class DocumentTemplateSchemaTests
{
    private static readonly Lazy<JsonSchema> s_schema = new(() =>
        JsonSchema.FromText(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "schema.json"))));

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task Schema_ExportedEmptyAndPopulatedManifestsValidate(bool populated)
    {
        var manifest = new DocumentTemplateManifest(populated ? [TemplateTestData.Entry()] : []);
        var node = JsonNode.Parse(manifest.ToJson())
            ?? throw new InvalidOperationException("The generated manifest was not valid JSON.");
        var result = s_schema.Value.Evaluate(JsonSerializer.SerializeToElement(node), new EvaluationOptions { RequireFormatValidation = true });
        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    [Arguments("sourceId", "\"00000000-0000-0000-0000-000000000000\"")]
    [Arguments("sourceId", "\"bad\"")]
    [Arguments("name", "\" padded\"")]
    [Arguments("name", "\"trailing \"")]
    [Arguments("documentType", "\"WORD\"")]
    [Arguments("languageCode", "null")]
    [Arguments("languageCode", "1.5")]
    [Arguments("description", "false")]
    [Arguments("file", "\"/outside.docx\"")]
    public async Task Schema_InvalidEntryRejected(string property, string json)
    {
        var node = JsonNode.Parse(new DocumentTemplateManifest([TemplateTestData.Entry()]).ToJson())!;
        node["templates"]![0]![property] = JsonNode.Parse(json);
        await Assert.That(s_schema.Value.Evaluate(JsonSerializer.SerializeToElement(node), new EvaluationOptions { RequireFormatValidation = true }).IsValid).IsFalse();
    }

    [Test]
    [Arguments("sourceId")]
    [Arguments("name")]
    [Arguments("documentType")]
    [Arguments("entity")]
    [Arguments("file")]
    [Arguments("languageCode")]
    [Arguments("description")]
    public async Task Schema_RequiredEntryPropertiesCannotBeOmitted(string property)
    {
        var node = JsonNode.Parse(new DocumentTemplateManifest([TemplateTestData.Entry()]).ToJson())!;
        node["templates"]![0]!.AsObject().Remove(property);
        await Assert.That(s_schema.Value.Evaluate(JsonSerializer.SerializeToElement(node)).IsValid).IsFalse();
    }

    [Test]
    [Arguments("""{"schemaVersion":1,"templates":[],"$schema":"relative.json"}""")]
    [Arguments("""{"schemaVersion":2,"templates":[]}""")]
    [Arguments("""{"schemaVersion":1,"templates":[],"status":false}""")]
    public async Task Schema_UnknownPropertiesVersionsAndRelativeSchemaUrisReject(string json)
    {
        var node = JsonNode.Parse(json) ?? throw new InvalidOperationException("The test input was not valid JSON.");
        await Assert.That(s_schema.Value.Evaluate(JsonSerializer.SerializeToElement(node), new EvaluationOptions { RequireFormatValidation = true }).IsValid).IsFalse();
    }
}
