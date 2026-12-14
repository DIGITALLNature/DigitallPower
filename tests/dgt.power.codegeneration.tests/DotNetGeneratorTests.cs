// SPDX-FileCopyrightText: DIGITALL Nature
// SPDX-License-Identifier: MS-RL

using dgt.power.codegeneration.Base;
using dgt.power.codegeneration.Constants;
using dgt.power.codegeneration.Generators;
using dgt.power.codegeneration.Logic;
using dgt.power.codegeneration.Services.Contracts;
using dgt.power.codegeneration.tests.Base;
using dgt.power.dataverse;
using dgt.power.tests.FakeExecutor;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Metadata;
using Attribute = dgt.power.dataverse.Attribute;

namespace dgt.power.codegeneration.tests;


[NotInParallel("AnsiConsole")]
public class DotNetGeneratorTests : CodeGenerationTestsBase
{
    protected override string ResourceDirectory => Path.Combine("Resources", "DotNetWorker");

    protected override CodeGenerationContextBuilder GetBuilder()
    {
        var organization = new Organization(Guid.NewGuid()) { LanguageCode = 1033 };
        return base.GetBuilder()
            .WithFakeMessageExecutor(new RetrieveOptionSetExecutor())
            .WithData(organization)
            .WithData(BuiltInSdkMessages);
    }

    // Every real Dataverse environment provides these as registered SdkMessage records, so the fake
    // organization data mirrors that to reflect reality (see MetadataService.s_builtInSdkMessages).
    private static IEnumerable<Entity> BuiltInSdkMessages =>
        new[]
        {
            "Assign", "Create", "Delete", "GrantAccess", "ModifyAccess", "Retrieve", "RetrieveMultiple",
            "RetrievePrincipalAccess", "RetrieveSharedPrincipalsAndAccess", "RevokeAccess", "SetState", "Update"
        }
        .Select(name => new SdkMessage(Guid.NewGuid()) { Name = name });

    [Test]
    public async Task ShouldFlushMetadataBeforeGenerationCompletes()
    {
        var accountMetadata = GetEntityMetadataResource(Account.EntityLogicalName);
        var context = GetBuilder().WithMetaData(accountMetadata).Build();
        var args = new CodeGenerationVerb { TargetDirectory = ArtifactDirectory };
        var config = new DotNetCodeGenerationConfig
        {
            Entities = new EntityScopeConfig { Names = [accountMetadata.LogicalName] },
            Output = new DotNetOutput { Include = new DotNetInclude { Metadata = true } }
        };

        await Assert.That(await context.DotNetGenerator.GenerateAsync(args, config)).IsTrue();

        var metadata = GetEntityMetadataArtifact(accountMetadata.LogicalName);
        await Assert.That(metadata.LogicalName).IsEqualTo(accountMetadata.LogicalName);
        await Assert.That(metadata.EntitySetName).IsEqualTo(accountMetadata.EntitySetName);
    }

    [Test]
    public async Task ShouldCreateModelDirectoryStructureIfNotExistent()
    {
        var config = new DotNetCodeGenerationConfig();
        var args = new CodeGenerationVerb { TargetDirectory = ArtifactDirectory };
        var context = GetContext();
        await context.DotNetGenerator.GenerateAsync(args, config);

        await Assert.That(Directory.Exists(GetArtifactPath(args.Folder))).IsTrue();
        await Assert.That(Directory.Exists($"{GetArtifactPath(args.Folder)}/{Folders.DotNet}")).IsTrue();
    }

    [Test]
    public async Task ShouldDeleteAllExistingFilesInModelFolder()
    {
        var config = new DotNetCodeGenerationConfig();
        var args = new CodeGenerationVerb { TargetDirectory = ArtifactDirectory };

        var modelPath = GetArtifactPath(args.Folder);
        var dotNetPath = GetArtifactPath($"{args.Folder}/{Folders.DotNet}");
        Directory.CreateDirectory(modelPath);
        Directory.CreateDirectory(dotNetPath);
        var existingFilePath = $"{dotNetPath}/Testentity.cs";
        await File.WriteAllTextAsync(existingFilePath, "public class TestEntity : Entity { }");

        await GetContext().DotNetGenerator.GenerateAsync(args, config);

        await Assert.That(Directory.Exists(modelPath)).IsTrue();
        await Assert.That(Directory.Exists(dotNetPath)).IsTrue();
        await Assert.That(Directory.GetFileSystemEntries(dotNetPath)).Count().IsEqualTo(2); // SdkMessageNames.cs, Context.cs
        await Assert.That(File.Exists(existingFilePath)).IsFalse();
    }

    [Test]
    public async Task ShouldPreserveExistingOutputWhenMetadataRetrievalFails()
    {
        var args = new CodeGenerationVerb { TargetDirectory = ArtifactDirectory };
        var dotNetPath = GetArtifactPath($"{args.Folder}/{Folders.DotNet}");
        Directory.CreateDirectory(dotNetPath);
        var existingFilePath = Path.Combine(dotNetPath, "Existing.cs");
        await File.WriteAllTextAsync(existingFilePath, "existing generated output");

        var metadataService = Mock.Of<IMetadataService>();
        metadataService.RetrieveSdkMessageNamesAsync(Any<IReadOnlyCollection<string>>(), Any<CancellationToken>())
            .Throws(new InvalidOperationException("Metadata unavailable"));
        var generator = new DotNetGenerator(metadataService.Object, TestConsole);

        await Assert.That(() => generator.GenerateAsync(args, new DotNetCodeGenerationConfig()))
            .Throws<InvalidOperationException>();

        await Assert.That(await File.ReadAllTextAsync(existingFilePath)).IsEqualTo("existing generated output");
    }

    [Test]
    public async Task ShouldAlwaysGenerateSdkMessageNames()
    {
        var config = new DotNetCodeGenerationConfig();
        var args = new CodeGenerationVerb { TargetDirectory = ArtifactDirectory };

        var context = GetBuilder().Build();
        await context.DotNetGenerator.GenerateAsync(args, config);

        var dotNetPath = GetArtifactPath($"{args.Folder}/{Folders.DotNet}");
        await Assert.That(File.Exists($"{dotNetPath}/{FileNames.DotNet.SdkMessageNames}.cs")).IsTrue();
    }

    [Test]
    public async Task ShouldNotDuplicateConstantWhenBuiltInSdkMessageIsExplicitlyRequested()
    {
        // "Create" is one of the always-generated built-in SDK messages (already seeded via GetBuilder's
        // BuiltInSdkMessages). Explicitly requesting it again (e.g. via AdditionalSdkMessages) must not
        // produce a second, duplicate constant in SdkMessageNames.cs, which would be a compile error.
        var config = new DotNetCodeGenerationConfig { Requests = ["Create"] };
        var args = new CodeGenerationVerb { TargetDirectory = ArtifactDirectory };

        var context = GetBuilder().Build();

        await context.DotNetGenerator.GenerateAsync(args, config);

        var dotNetPath = GetArtifactPath($"{args.Folder}/{Folders.DotNet}");
        var messagesPath = $"{dotNetPath}/{FileNames.DotNet.SdkMessageNames}.cs";
        var messagesCode = await File.ReadAllTextAsync(messagesPath);

        var occurrences = messagesCode.Split("public const string Create = \"Create\";").Length - 1;
        await Assert.That(occurrences).IsEqualTo(1);
    }

    [Test]
    public async Task ShouldGenerateDataContext()
    {
        var config = new DotNetCodeGenerationConfig();
        var args = new CodeGenerationVerb { TargetDirectory = ArtifactDirectory };

        var context = GetBuilder().Build();
        await context.DotNetGenerator.GenerateAsync(args, config);

        var dotNetPath = GetArtifactPath($"{args.Folder}/{Folders.DotNet}");
        await Assert.That(File.Exists($"{dotNetPath}/{FileNames.DotNet.Context}.cs")).IsTrue();
    }

    [Test]
    public async Task ShouldGenerateAdditionalSdkMessages()
    {
        var customApi = new SdkMessage(Guid.NewGuid()) { Name = "Custom API Message" };
        var action = new SdkMessage(Guid.NewGuid()) { Name = "Action" };
        var additionalMessage = new SdkMessage(Guid.NewGuid()) { Name = "AdditionalMessage" };
        var config = new DotNetCodeGenerationConfig
        {
            Requests = [action.Name, customApi.Name, additionalMessage.Name]
        };
        var args = new CodeGenerationVerb { TargetDirectory = ArtifactDirectory };

        var context = GetBuilder()
            .WithData(customApi)
            .WithData(action)
            .WithData(additionalMessage)
            .Build();

        await context.DotNetGenerator.GenerateAsync(args, config);

        var dotNetPath = GetArtifactPath($"{args.Folder}/{Folders.DotNet}");

        var messagesPath = $"{dotNetPath}/{FileNames.DotNet.SdkMessageNames}.cs";
        await Assert.That(File.Exists(messagesPath)).IsTrue();
        var messagesCode = await File.ReadAllTextAsync(messagesPath);
        await Assert.That(messagesCode).Contains($"public const string {Formatter.CamelCase(action.Name)} = \"{action.Name}\";");
        await Assert.That(messagesCode).Contains($"public const string {Formatter.CamelCase(customApi.Name)} = \"{customApi.Name}\";");
        await Assert.That(messagesCode).Contains($"public const string {Formatter.CamelCase(additionalMessage.Name)} = \"{additionalMessage.Name}\";");

        // A plain SDK message (neither a Custom API nor a classic Action) has no parameter metadata
        // available, so no request/response class is generated for it — only its name constant above.
        var actionsPath = $"{dotNetPath}/{FileNames.DotNet.Actions}.cs";
        var actionsCode = await File.ReadAllTextAsync(actionsPath);
        await Assert.That(actionsCode).DoesNotContain($"{Formatter.CamelCase(additionalMessage.Name)}Request");
    }

    [Test]
    public async Task ShouldNotGenerateRequestResponseClassesForPlainSdkMessages()
    {
        var associateMessage = new SdkMessage(Guid.NewGuid()) { Name = "Associate" };
        var mergeMessage = new SdkMessage(Guid.NewGuid()) { Name = "Merge" };
        var config = new DotNetCodeGenerationConfig
        {
            Requests = [associateMessage.Name, mergeMessage.Name]
        };
        var args = new CodeGenerationVerb { TargetDirectory = ArtifactDirectory };

        var context = GetBuilder()
            .WithData(associateMessage)
            .WithData(mergeMessage)
            .Build();

        await context.DotNetGenerator.GenerateAsync(args, config);

        var dotNetPath = GetArtifactPath($"{args.Folder}/{Folders.DotNet}");

        // Plain SDK messages (whether out-of-the-box, like Associate/Merge, or otherwise) have no
        // parameter metadata available, so generating a request/response class for them would always be
        // an empty, useless shell — and for out-of-the-box messages it would additionally conflict with
        // the SDK's own strongly typed request/response classes.
        var actionsPath = $"{dotNetPath}/{FileNames.DotNet.Actions}.cs";
        var actionsCode = await File.ReadAllTextAsync(actionsPath);
        await Assert.That(actionsCode).DoesNotContain($"{Formatter.CamelCase(associateMessage.Name)}Request");
        await Assert.That(actionsCode).DoesNotContain($"{Formatter.CamelCase(mergeMessage.Name)}Request");

        // The message name constants must still be generated regardless of the above.
        var messagesPath = $"{dotNetPath}/{FileNames.DotNet.SdkMessageNames}.cs";
        var messagesCode = await File.ReadAllTextAsync(messagesPath);
        await Assert.That(messagesCode).Contains($"public const string {Formatter.CamelCase(associateMessage.Name)} = \"{associateMessage.Name}\";");
        await Assert.That(messagesCode).Contains($"public const string {Formatter.CamelCase(mergeMessage.Name)} = \"{mergeMessage.Name}\";");

        // Both messages are real SdkMessage records, so no "unknown message" warning should be raised.
        await Assert.That(TestConsole.Output).DoesNotContain("is not a known SDK message");
    }

    [Test]
    public async Task ShouldNotGenerateRequestResponseClassForUnknownSdkMessage()
    {
        // "DoesNotExist" is not a Custom API, classic Action, or a real SdkMessage record in this
        // environment (no SdkMessage entity is registered for it below) — it should be dropped entirely
        // instead of silently producing an empty request/response class pair, and the user should be
        // warned so they can catch a possible typo.
        var config = new DotNetCodeGenerationConfig { Requests = ["DoesNotExist"] };
        var args = new CodeGenerationVerb { TargetDirectory = ArtifactDirectory };

        var context = GetBuilder().Build();
        await context.DotNetGenerator.GenerateAsync(args, config);

        var dotNetPath = GetArtifactPath($"{args.Folder}/{Folders.DotNet}");

        var actionsPath = $"{dotNetPath}/{FileNames.DotNet.Actions}.cs";
        var actionsCode = await File.ReadAllTextAsync(actionsPath);
        await Assert.That(actionsCode).DoesNotContain("DoesNotExistRequest");

        // Since the message doesn't exist, its constant must not be fabricated in SdkMessageNames.cs either.
        var messagesPath = $"{dotNetPath}/{FileNames.DotNet.SdkMessageNames}.cs";
        var messagesCode = await File.ReadAllTextAsync(messagesPath);
        await Assert.That(messagesCode).DoesNotContain("DoesNotExist");

        // The user should be warned that the unknown message was skipped, hinting at a possible typo.
        await Assert.That(TestConsole.Output).Contains("'DoesNotExist' is not a known SDK message");
    }

    [Test]
    public async Task ShouldGenerateActionsAndCustomApis()
    {
        var actionMessage = new SdkMessage(Guid.NewGuid()) { Name = "Action" };
        var actionProcess = new Workflow(Guid.NewGuid())
        {
            UniqueName = actionMessage.Name,
            Type = new OptionSetValue(Workflow.Options.Type.Definition),
            Category = new OptionSetValue(Workflow.Options.Category.Action),
            Xaml = GetResourceAsString("action.xaml"),
            [Workflow.LogicalNames.SdkMessageId] = actionMessage.ToEntityReference()
        };
        var customApiMessage = new SdkMessage(Guid.NewGuid()) { Name = "CustomApi" };
        var customApi = new CustomAPI(Guid.NewGuid()) { UniqueName = customApiMessage.Name, SdkMessageId = customApiMessage.ToEntityReference() };
        var customApiRequestParameter = new CustomAPIRequestParameter(Guid.NewGuid())
        {
            UniqueName = "StringParameter",
            Name = "String Parameter",
            Description = "String",
            Type = new OptionSetValue(CustomAPIRequestParameter.Options.Type.String),
            CustomAPIId = customApi.ToEntityReference(),
            IsOptional = false
        };
        var customApiResponseProperty = new CustomAPIResponseProperty(Guid.NewGuid())
        {
            UniqueName = "StringResult",
            Name = "String Result",
            Description = "string",
            Type = new OptionSetValue(CustomAPIResponseProperty.Options.Type.String),
            CustomAPIId = customApi.ToEntityReference()
        };
        var config = new DotNetCodeGenerationConfig { Requests = [actionMessage.Name, customApi.UniqueName] };
        var args = new CodeGenerationVerb { TargetDirectory = ArtifactDirectory };

        var context = GetBuilder()
            .WithData(actionMessage)
            .WithData(actionProcess)
            .WithData(customApiMessage)
            .WithData(customApi)
            .WithData(customApiRequestParameter)
            .WithData(customApiResponseProperty)
            .Build();

        await context.DotNetGenerator.GenerateAsync(args, config);

        var dotNetPath = GetArtifactPath($"{args.Folder}/{Folders.DotNet}");

        var messagesPath = $"{dotNetPath}/{FileNames.DotNet.Actions}.cs";
        await Assert.That(File.Exists(messagesPath)).IsTrue();
        var messagesCode = await File.ReadAllTextAsync(messagesPath);
        await Assert.That(messagesCode).Contains($"public class {Formatter.CamelCase(actionProcess.UniqueName)}Request : OrganizationRequest");
        await Assert.That(messagesCode).Contains($"public class {Formatter.CamelCase(customApi.UniqueName)}Request : OrganizationRequest");
    }

    [Test]
    public async Task ShouldSuppressGenerationOfActions()
    {
        var config = new DotNetCodeGenerationConfig();
        var args = new CodeGenerationVerb { TargetDirectory = ArtifactDirectory };

        var context = GetBuilder().Build();
        await context.DotNetGenerator.GenerateAsync(args, config);

        var dotNetPath = GetArtifactPath($"{args.Folder}/{Folders.DotNet}");
        var messagesPath = $"{dotNetPath}/{FileNames.DotNet.Actions}.cs";
        await Assert.That(File.Exists(messagesPath)).IsFalse();
    }

    [Test]
    public async Task ShouldGenerateSpecifiedGlobalOptionSets()
    {
        var activityPointerMetadata = GetEntityMetadataResource("activitypointer");
        var globalOptionSet = activityPointerMetadata.Attributes.OfType<PicklistAttributeMetadata>()
            .Select(x => x.OptionSet)
            .First(x => x.IsGlobal == true);
        var config = new DotNetCodeGenerationConfig { OptionSets = [globalOptionSet.Name] };
        var args = new CodeGenerationVerb { TargetDirectory = ArtifactDirectory };

        var context = GetBuilder()
            .WithMetaData(activityPointerMetadata)
            .Build();

        await context.DotNetGenerator.GenerateAsync(args, config);

        var dotnetPath = GetArtifactPath(Path.Combine(args.Folder, Folders.DotNet));
        var optionSetPath = Path.Combine(dotnetPath, $"{FileNames.DotNet.OptionSetValues}.cs");
        await Assert.That(File.Exists(optionSetPath)).IsTrue();
    }

    [Test]
    public async Task ShouldGenerateSpecificEntity()
    {
        var accountMetadata = GetEntityMetadataResource(Account.EntityLogicalName);
        var config = new DotNetCodeGenerationConfig
        {
            Entities = new EntityScopeConfig { Names = [accountMetadata.LogicalName] }
        };
        var args = new CodeGenerationVerb { TargetDirectory = ArtifactDirectory };

        var context = GetBuilder()
            .WithMetaData(accountMetadata)
            .Build();

        await context.DotNetGenerator.GenerateAsync(args, config);

        var dotnetPath = GetArtifactPath(Path.Combine(args.Folder, Folders.DotNet));
        var accountPath = Path.Combine(dotnetPath, "Account.cs");
        await Assert.That(File.Exists(accountPath)).IsTrue();
    }

    [Test]
    public async Task ShouldGenerateTypedConfigEntityForModernAndFrameworkTargets()
    {
        var accountMetadata = GetEntityMetadataResource(Account.EntityLogicalName);

        foreach (var target in new[] { DotNetTarget.Modern, DotNetTarget.Framework })
        {
            var args = new CodeGenerationVerb
            {
                TargetDirectory = Path.Combine(ArtifactDirectory, target.ToString())
            };
            var config = new DotNetCodeGenerationConfig
            {
                Namespace = "Contoso.Dataverse.Model",
                Entities = new EntityScopeConfig { Names = [accountMetadata.LogicalName] },
                Output = new DotNetOutput { Target = target }
            };

            var context = GetBuilder()
                .WithMetaData(accountMetadata)
                .Build();
            await context.DotNetGenerator.GenerateAsync(args, config);

            var dotNetPath = Path.Combine(args.TargetDirectory, args.Folder, Folders.DotNet);
            var accountFile = Path.Combine(dotNetPath, "Account.cs");
            await Assert.That(File.Exists(accountFile)).IsTrue();
            await Assert.That(File.Exists(Path.Combine(dotNetPath, $"{FileNames.DotNet.Context}.cs"))).IsTrue();
            var generatedEntity = await File.ReadAllTextAsync(accountFile);
            await Assert.That(generatedEntity).Contains("namespace Contoso.Dataverse.Model");
            if (target == DotNetTarget.Modern)
            {
                await Assert.That(generatedEntity).Contains("GetAttributeValue<string?>(");
                await Assert.That(generatedEntity).DoesNotContain("using System;");
            }
            else
            {
                await Assert.That(generatedEntity).Contains("GetAttributeValue<string>(");
                await Assert.That(generatedEntity).Contains("using System;");
                await Assert.That(generatedEntity).DoesNotContain("GetAttributeValue<string?>(");
            }
        }
    }

    [Test]
    public async Task ShouldUseDefaultOptionLabelsWhenLabelNotSet()
    {
        var attributeMetadata = GetEntityMetadataResource(Attribute.EntityLogicalName);

        var validForReadOptionMetadata = attributeMetadata
            .Attributes
            .Where(x => x.LogicalName == Attribute.LogicalNames.ValidForReadAPI)
            .OfType<BooleanAttributeMetadata>()
            .Select(x => x.OptionSet)
            .Single();
        await Assert.That(validForReadOptionMetadata.TrueOption).IsNull();
        await Assert.That(validForReadOptionMetadata.FalseOption).IsNull();

        var context = GetBuilder()
            .WithMetaData(attributeMetadata)
            .Build();

        var config = new DotNetCodeGenerationConfig
        {
            Entities = new EntityScopeConfig { Names = [attributeMetadata.LogicalName] }
        };
        var args = new CodeGenerationVerb { TargetDirectory = ArtifactDirectory };
        await context.DotNetGenerator.GenerateAsync(args, config);

        var dotNetPath = GetArtifactPath(Path.Combine(args.Folder, Folders.DotNet));
        var attributePath = Path.Combine(dotNetPath, "Attribute.cs");
        await Assert.That(File.Exists(attributePath)).IsTrue();
        var attributeCode = await File.ReadAllTextAsync(attributePath);

        await Assert.That(attributeCode).Contains($"public const bool {Labels.DefaultFalse} = false;");
        await Assert.That(attributeCode).Contains($"public const bool {Labels.DefaultTrue} = true;");
    }

    [Test]
    public async Task ShouldOnlySyncBaseIdForPrimaryKeyAttributeSetter()
    {
        // Regression test for https://github.com/DIGITALLNature/DigitallPower/issues/234:
        // Multiple non-primary GUID attributes (e.g. businesstypecodename, donotbulkpostalmailname,
        // createdbyexternalparty on account) carry IsPrimaryId=true in Dataverse metadata, but only
        // the entity's PrimaryIdAttribute setter may synchronize base.Id.
        var accountMetadata = GetEntityMetadataResource(Account.EntityLogicalName);
        var args = new CodeGenerationVerb { TargetDirectory = ArtifactDirectory };
        var config = new DotNetCodeGenerationConfig
        {
            Entities = new EntityScopeConfig { Names = [accountMetadata.LogicalName] },
            Output = new DotNetOutput { EditableReadOnly = true }
        };

        var context = GetBuilder()
            .WithMetaData(accountMetadata)
            .Build();

        await context.DotNetGenerator.GenerateAsync(args, config);

        var dotNetPath = GetArtifactPath(Path.Combine(args.Folder, Folders.DotNet));
        var accountCode = await File.ReadAllTextAsync(Path.Combine(dotNetPath, "Account.cs"));

        // base.Id must be assigned exactly once — in the AccountId (primary key) setter.
        var baseIdOccurrences = accountCode.Split("base.Id = ").Length - 1;
        await Assert.That(baseIdOccurrences).IsEqualTo(1);

        // Non-primary GUID attributes (e.g. Address1AddressId, Address2AddressId) must not
        // contain a base.Id assignment in their setters.
        foreach (var propertyName in new[] { "Address1AddressId", "Address2AddressId" })
        {
            var propertyStart = accountCode.IndexOf($"public Guid? {propertyName}", StringComparison.Ordinal);
            await Assert.That(propertyStart).IsGreaterThan(-1);
            var setterStart = accountCode.IndexOf("set", propertyStart, StringComparison.Ordinal);
            var nextProperty = accountCode.IndexOf("public ", setterStart, StringComparison.Ordinal);
            var setterBlock = accountCode.Substring(setterStart, nextProperty - setterStart);
            await Assert.That(setterBlock).DoesNotContain("base.Id = ");
        }
    }
}
