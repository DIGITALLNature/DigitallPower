// SPDX-FileCopyrightText: DIGITALL Nature
// SPDX-License-Identifier: MS-RL

using dgt.power.common;
using dgt.power.tests;
using dgt.power.usermapping.Commands;
using Digitall.Dataverse.Testing;
using Digitall.Dataverse.Testing.OrganizationRequests;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;
using Microsoft.Xrm.Sdk.Query;
using Spectre.Console.Testing;

namespace dgt.power.usermapping.tests.Commands;

public class UserMappingCommandTests
{
    [Test]
    public async Task CsvWorkflow_ExportsOfflineAndReportsExcludedUsers()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var connection = Mock.Of<IDataverseConnection>();
            using var console = new TestConsole();
            console.Profile.Width = 200;
            var draft = Path.Combine(directory.FullName, "draft.csv");
            var output = Path.Combine(directory.FullName, "usermapping.csv");
            var init = new CommandTestContextBuilder<UserMappingInitCommand, UserMappingInitSettings>()
                .WithServiceCollection(new TestServiceCollection().AddSingleton(connection.Object))
                .WithAnsiConsole(console).WithFakeMessageExecutor(new UsersExecutor())
                .WithCustomConfiguration(service => connection.GetServiceAsync().Returns(() => service))
                .Build();

            var initResult = init.Execute(new UserMappingInitSettings { Output = draft });
            await Assert.That(initResult).IsTrue();
            await Assert.That(await File.ReadAllTextAsync(draft)).IsEqualTo("Source,Destination\r\nsource@example.com,\r\n");
            await Assert.That(console.Output).Contains("[Deleted]");
            await Assert.That(console.Output).Contains("directory account is soft-deleted");
            await File.WriteAllTextAsync(draft, "Source,Destination\r\nsource@example.com,target@example.com\r\n");

            var export = ExportContext(console);
            var exportResult = export.Execute(new UserMappingExportSettings { Input = draft, Output = output });
            await Assert.That(exportResult).IsTrue();
            await Assert.That(await File.ReadAllTextAsync(output)).IsEqualTo(
                "Source,Destination\r\nsource@example.com,target@example.com\r\n");
            await Assert.That(console.Output).Contains("destination accounts and licenses were not checked");
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Test]
    public async Task WorkbookWorkflow_ExportsOfflineAndReportsIgnoredUser()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var connection = Mock.Of<IDataverseConnection>();
            using var console = new TestConsole();
            console.Profile.Width = 200;
            var draft = Path.Combine(directory.FullName, "draft.xlsx");
            var output = Path.Combine(directory.FullName, "usermapping.csv");
            var init = new CommandTestContextBuilder<UserMappingInitCommand, UserMappingInitSettings>()
                .WithServiceCollection(new TestServiceCollection().AddSingleton(connection.Object))
                .WithAnsiConsole(console).WithFakeMessageExecutor(new UsersExecutor(includeSecond: true))
                .WithCustomConfiguration(service => connection.GetServiceAsync().Returns(() => service))
                .Build();
            await Assert.That(init.Execute(new UserMappingInitSettings { Output = draft, Format = "xlsx" })).IsTrue();
            using (var document = SpreadsheetDocument.Open(draft, true))
            {
                var rows = document.WorkbookPart!.WorksheetParts.Single().Worksheet!
                    .GetFirstChild<SheetData>()!.Elements<Row>().ToArray();
                ReplaceCell(rows[1], "B2", "target@example.com");
                var ignore = rows[1].Elements<Cell>().Single(cell => cell.CellReference?.Value == "C2");
                rows[1].ReplaceChild(new Cell
                {
                    CellReference = "C2", DataType = CellValues.String,
                    CellFormula = new CellFormula("IF(FALSE,\"Yes\",\"\")"), CellValue = new CellValue("")
                }, ignore);
                ReplaceCell(rows[2], "C3", "Yes");
            }
            var original = await File.ReadAllBytesAsync(draft);

            var result = ExportContext(console).Execute(new UserMappingExportSettings { Input = draft, Output = output });
            await Assert.That(result).IsTrue();
            await Assert.That(await File.ReadAllTextAsync(output)).IsEqualTo(
                "Source,Destination\r\nsource@example.com,target@example.com\r\n");
            await Assert.That(console.Output).Contains("Ignored: Row 3: historical@example.com");
            await Assert.That((await File.ReadAllBytesAsync(draft)).SequenceEqual(original)).IsTrue();
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Test]
    public async Task WorkbookWorkflow_WithAssignmentReview_PreservesTwoColumnExport()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var connection = Mock.Of<IDataverseConnection>();
            using var console = new TestConsole();
            var draft = Path.Combine(directory.FullName, "draft.xlsx");
            var output = Path.Combine(directory.FullName, "usermapping.csv");
            var init = new CommandTestContextBuilder<UserMappingInitCommand, UserMappingInitSettings>()
                .WithServiceCollection(new TestServiceCollection().AddSingleton(connection.Object))
                .WithAnsiConsole(console).WithFakeMessageExecutor(new ReviewExecutor())
                .WithCustomConfiguration(service => connection.GetServiceAsync().Returns(() => service))
                .Build();
            await Assert.That(init.Execute(new UserMappingInitSettings
                { Output = draft, Format = "xlsx", Roles = true, Teams = true, BusinessUnit = true })).IsTrue();
            using (var document = SpreadsheetDocument.Open(draft, true))
            {
                var rows = document.WorkbookPart!.WorksheetParts.Single().Worksheet!
                    .GetFirstChild<SheetData>()!.Elements<Row>().ToArray();
                await Assert.That(rows[1].Elements<Cell>().Single(cell => cell.CellReference == "F2").InlineString!.InnerText)
                    .IsEqualTo("Direct, Shared, Team role *");
                await Assert.That(rows[1].Elements<Cell>().Single(cell => cell.CellReference == "G2").InlineString!.InnerText)
                    .IsEqualTo("Sales (1 additional access team)");
                await Assert.That(rows[1].Elements<Cell>().Single(cell => cell.CellReference == "H2").InlineString!.InnerText)
                    .IsEqualTo("North");
                ReplaceCell(rows[1], "B2", "target@example.com");
            }

            await Assert.That(ExportContext(console).Execute(new UserMappingExportSettings { Input = draft, Output = output })).IsTrue();
            await Assert.That(await File.ReadAllTextAsync(output)).IsEqualTo(
                "Source,Destination\r\nsource@example.com,target@example.com\r\n");
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Test]
    public async Task Init_SelectedTables_CombinesOwnersAndKeepsUnobservedUsers()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var connection = Mock.Of<IDataverseConnection>();
            using var console = new TestConsole();
            console.Profile.Width = 200;
            var draft = Path.Combine(directory.FullName, "draft.xlsx");
            var records = new OwnershipRecordsExecutor();
            var init = new CommandTestContextBuilder<UserMappingInitCommand, UserMappingInitSettings>()
                .WithServiceCollection(new TestServiceCollection().AddSingleton(connection.Object))
                .WithAnsiConsole(console).WithFakeMessageExecutor(records)
                .WithFakeMessageExecutor(new OwnershipMetadataExecutor())
                .WithCustomConfiguration(service => connection.GetServiceAsync().Returns(() => service))
                .Build();

            var success = init.Execute(new UserMappingInitSettings
            {
                Output = draft, Format = "xlsx", Owners = "selected", Tables = " account, contact "
            });

            await Assert.That(success).IsTrue();
            await Assert.That(records.Pages).IsEquivalentTo([
                ("account", 1, (string?)null), ("account", 2, "next"),
                ("contact", 1, (string?)null), ("contact", 2, "next")]);
            using var document = SpreadsheetDocument.Open(draft, false);
            var rows = document.WorkbookPart!.WorksheetParts.Single().Worksheet!
                .GetFirstChild<SheetData>()!.Elements<Row>().Skip(1).ToArray();
            var values = rows.ToDictionary(
                row => row.Elements<Cell>().Single(cell => cell.CellReference!.Value!.StartsWith("A", StringComparison.Ordinal)).InnerText,
                row => row.Elements<Cell>().Single(cell => cell.CellReference!.Value!.StartsWith("F", StringComparison.Ordinal)).InnerText);
            await Assert.That(values.Count).IsEqualTo(4);
            await Assert.That(values["account@example.com"]).IsEqualTo("account");
            await Assert.That(values["contact@example.com"]).IsEqualTo("contact");
            await Assert.That(values["both@example.com"]).IsEqualTo("account, contact");
            await Assert.That(values["none@example.com"]).IsEqualTo("");
            await Assert.That(console.Output).Contains("Observed owner: account@example.com (account)");
            await Assert.That(console.Output).Contains("Observed owner: contact@example.com (contact)");
            await Assert.That(console.Output).Contains("Observed owner: both@example.com (account, contact)");
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Test]
    public async Task Init_ExistingDraft_RequiresOverwriteBeforeAuthenticating()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var draft = Path.Combine(directory.FullName, "draft.csv");
            await File.WriteAllTextAsync(draft, "original");
            var connection = Mock.Of<IDataverseConnection>();
            var calls = 0;
            using var console = new TestConsole();
            var init = new CommandTestContextBuilder<UserMappingInitCommand, UserMappingInitSettings>()
                .WithServiceCollection(new TestServiceCollection().AddSingleton(connection.Object))
                .WithAnsiConsole(console).WithFakeMessageExecutor(new UsersExecutor())
                .WithCustomConfiguration(service => connection.GetServiceAsync().Returns(() =>
                {
                    calls++;
                    return service;
                })).Build();

            var result = init.Execute(new UserMappingInitSettings { Output = draft });
            await Assert.That(result).IsFalse();
            await Assert.That(calls).IsZero();
            await Assert.That(await File.ReadAllTextAsync(draft)).IsEqualTo("original");
            await Assert.That(init.Execute(new UserMappingInitSettings { Output = draft, Overwrite = true })).IsTrue();
            await Assert.That(calls).IsEqualTo(1);
            await Assert.That(await File.ReadAllTextAsync(draft)).IsEqualTo("Source,Destination\r\nsource@example.com,\r\n");
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Test]
    public async Task Export_InputIsOutput_RejectsEvenWithOverwrite()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var path = Path.Combine(directory.FullName, "usermapping.csv");
            const string original = "Source,Destination\r\nsource@example.com,target@example.com\r\n";
            await File.WriteAllTextAsync(path, original);
            using var console = new TestConsole();
            var result = ExportContext(console).Execute(new UserMappingExportSettings
                { Input = path, Output = path, Overwrite = true });
            await Assert.That(result).IsFalse();
            await Assert.That(await File.ReadAllTextAsync(path)).IsEqualTo(original);
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Test]
    [Arguments("Source,Destination\r\nsource@example.com,\r\n", "Destination is required")]
    [Arguments("Source,Destination\r\nsource@example.com,target@example.com\r\nSOURCE@example.com,other@example.com\r\n", "Source duplicates row 2")]
    [Arguments("Source,Destination\r\n\"unterminated", "Unterminated CSV")]
    public async Task Export_InvalidDraft_DoesNotReplaceExistingOutput(string input, string diagnostic)
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var draft = Path.Combine(directory.FullName, "draft.csv");
            var output = Path.Combine(directory.FullName, "usermapping.csv");
            await File.WriteAllTextAsync(draft, input);
            await File.WriteAllTextAsync(output, "original");
            using var console = new TestConsole();
            var command = ExportContext(console);

            var result = command.Execute(new UserMappingExportSettings { Input = draft, Output = output, Overwrite = true });

            await Assert.That(result).IsFalse();
            await Assert.That(await File.ReadAllTextAsync(output)).IsEqualTo("original");
            await Assert.That(console.Output).Contains(diagnostic);
        }
        finally
        {
            directory.Delete(true);
        }
    }

    private static CommandTestContext<UserMappingExportCommand, UserMappingExportSettings> ExportContext(TestConsole console) =>
        new CommandTestContextBuilder<UserMappingExportCommand, UserMappingExportSettings>()
            .WithServiceCollection(new ServiceCollection().AddSingleton<ICommandSpanFactory, TestSpanFactory>())
            .WithAnsiConsole(console)
            .Build();

    private static void ReplaceCell(Row row, string reference, string value)
    {
        var old = row.Elements<Cell>().Single(cell => cell.CellReference?.Value == reference);
        row.ReplaceChild(new Cell
        {
            CellReference = reference, DataType = CellValues.InlineString,
            InlineString = new InlineString(new List<OpenXmlElement> { new Text(value) })
        }, old);
    }

    private sealed class UsersExecutor(bool includeSecond = false) : IOrganizationRequestFake
    {
        public Type ForType => typeof(RetrieveMultipleRequest);

        public OrganizationResponse Execute(OrganizationRequest organizationRequest, FakeOrganizationService fakeOrganizationService)
        {
            var query = (QueryExpression)((RetrieveMultipleRequest)organizationRequest).Query;
            if (query.EntityName != "systemuser")
            {
                throw new InvalidOperationException($"Unexpected table {query.EntityName}");
            }
            var users = new List<Entity>
            {
                new("systemuser", Guid.NewGuid())
                {
                    ["fullname"] = "Source", ["windowsliveid"] = "source@example.com",
                    ["accessmode"] = new OptionSetValue(0), ["azurestate"] = new OptionSetValue(0)
                }
            };
            if (includeSecond)
            {
                users.Add(new Entity("systemuser", Guid.NewGuid())
                {
                    ["fullname"] = "Historical", ["windowsliveid"] = "historical@example.com",
                    ["accessmode"] = new OptionSetValue(0), ["azurestate"] = new OptionSetValue(0),
                    ["isdisabled"] = true
                });
            }
            users.Add(new Entity("systemuser", Guid.NewGuid())
            {
                ["fullname"] = "[Deleted]", ["windowsliveid"] = "deleted@example.com",
                ["accessmode"] = new OptionSetValue(0), ["azurestate"] = new OptionSetValue(1)
            });
            return new RetrieveMultipleResponse
            {
                [nameof(RetrieveMultipleResponse.EntityCollection)] = new EntityCollection(users)
            };
        }
    }

    private sealed class OwnershipMetadataExecutor : IOrganizationRequestFake
    {
        public Type ForType => typeof(RetrieveAllEntitiesRequest);

        public OrganizationResponse Execute(OrganizationRequest organizationRequest, FakeOrganizationService fakeOrganizationService) =>
            new RetrieveAllEntitiesResponse
            {
                Results = { ["EntityMetadata"] = new EntityMetadata[]
                {
                    new() { LogicalName = "account", OwnershipType = OwnershipTypes.UserOwned },
                    new() { LogicalName = "contact", OwnershipType = OwnershipTypes.UserOwned }
                } }
            };
    }

    private sealed class OwnershipRecordsExecutor : IOrganizationRequestFake
    {
        private readonly Guid _account = Guid.NewGuid();
        private readonly Guid _contact = Guid.NewGuid();
        private readonly Guid _both = Guid.NewGuid();
        private readonly Guid _none = Guid.NewGuid();
        public Type ForType => typeof(RetrieveMultipleRequest);
        public List<(string Table, int Page, string? Cookie)> Pages { get; } = [];

        public OrganizationResponse Execute(OrganizationRequest organizationRequest, FakeOrganizationService fakeOrganizationService)
        {
            var query = (QueryExpression)((RetrieveMultipleRequest)organizationRequest).Query;
            if (query.EntityName == "systemuser")
            {
                return Response([User(_account, "account"), User(_contact, "contact"),
                    User(_both, "both"), User(_none, "none")]);
            }
            var page = query.PageInfo.PageNumber;
            Pages.Add((query.EntityName, page, query.PageInfo.PagingCookie));
            var id = page == 2 ? _both : query.EntityName switch
            {
                "account" => _account,
                "contact" => _contact,
                _ => throw new InvalidOperationException($"Unexpected table {query.EntityName}")
            };
            return Response([new Entity(query.EntityName, Guid.NewGuid())
            {
                ["ownerid"] = new EntityReference("systemuser", id)
            }], page == 1);
        }

        private static Entity User(Guid id, string name) => new("systemuser", id)
        {
            ["fullname"] = name, ["windowsliveid"] = $"{name}@example.com",
            ["accessmode"] = new OptionSetValue(0), ["azurestate"] = new OptionSetValue(0)
        };

        private static RetrieveMultipleResponse Response(Entity[] rows, bool more = false) => new()
        {
            [nameof(RetrieveMultipleResponse.EntityCollection)] = new EntityCollection(rows)
            {
                MoreRecords = more, PagingCookie = more ? "next" : null
            }
        };
    }

    private sealed class ReviewExecutor : IOrganizationRequestFake
    {
        private readonly Guid _userId = Guid.NewGuid();
        public Type ForType => typeof(RetrieveMultipleRequest);

        public OrganizationResponse Execute(OrganizationRequest organizationRequest, FakeOrganizationService fakeOrganizationService)
        {
            var query = (QueryExpression)((RetrieveMultipleRequest)organizationRequest).Query;
            Entity[] rows;
            if (query.LinkEntities.Count == 0)
            {
                rows = [new Entity("systemuser", _userId)
                {
                    ["fullname"] = "Source", ["windowsliveid"] = "source@example.com",
                    ["accessmode"] = new OptionSetValue(0), ["azurestate"] = new OptionSetValue(0),
                    ["businessunitid"] = new EntityReference("businessunit", Guid.NewGuid()) { Name = "North" }
                }];
            }
            else if (query.LinkEntities.Single().LinkToEntityName == "systemuserroles")
            {
                rows = [Role("Direct"), Role("Shared")];
            }
            else if (query.LinkEntities.Single().LinkEntities.Single().LinkEntities.Count == 0)
            {
                rows = [Team("Default", true, 0), Team("Sales", false, 0), Team("Access", false, 1)];
            }
            else
            {
                rows = [Role("Shared"), Role("Team role")];
            }
            return new RetrieveMultipleResponse { [nameof(RetrieveMultipleResponse.EntityCollection)] = new EntityCollection(rows) };
        }

        private Entity Role(string name) => new("systemuser", _userId)
        {
            ["role.name"] = new AliasedValue("role", "name", name)
        };

        private Entity Team(string name, bool isDefault, int type) => new("systemuser", _userId)
        {
            ["team.name"] = new AliasedValue("team", "name", name),
            ["team.isdefault"] = new AliasedValue("team", "isdefault", isDefault),
            ["team.teamtype"] = new AliasedValue("team", "teamtype", new OptionSetValue(type)),
            ["team.teamid"] = new AliasedValue("team", "teamid", Guid.NewGuid())
        };
    }
}
