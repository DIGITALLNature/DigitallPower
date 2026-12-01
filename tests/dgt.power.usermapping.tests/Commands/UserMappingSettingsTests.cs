// SPDX-FileCopyrightText: DIGITALL Nature
// SPDX-License-Identifier: MS-RL

using dgt.power.usermapping.Commands;

namespace dgt.power.usermapping.tests.Commands;

public class UserMappingSettingsTests
{
    [Test]
    public async Task Init_InvalidScopeAndFormat_AreRejected()
    {
        await Assert.That(new UserMappingInitSettings { Output = "draft.csv", Owners = "selected" }.Validate().Successful).IsFalse();
        await Assert.That(new UserMappingInitSettings { Output = "draft.csv", Owners = "all", Tables = "account" }.Validate().Successful).IsFalse();
        await Assert.That(new UserMappingInitSettings { Output = "draft.csv", Tables = "account" }.Validate().Successful).IsFalse();
        await Assert.That(new UserMappingInitSettings { Output = "draft.csv", Owners = "selected", Tables = "*" }.Validate().Successful).IsFalse();
        await Assert.That(new UserMappingInitSettings { Output = "draft.csv", Format = "xlsx" }.Validate().Successful).IsFalse();
        await Assert.That(new UserMappingInitSettings { Output = "draft.xlsx", Format = "xlsx", Owners = "selected", Tables = "account" }.Validate().Successful).IsTrue();
    }

    [Test]
    [Arguments("account,contact", true)]
    [Arguments(" account , contact ", true)]
    [Arguments("account,,contact", false)]
    [Arguments(",account", false)]
    [Arguments("account,", false)]
    [Arguments("account,  ", false)]
    [Arguments("account,con*tact", false)]
    [Arguments("", false)]
    public async Task Init_TableList_ValidatesEachEntry(string tables, bool valid)
    {
        var settings = new UserMappingInitSettings { Output = "draft.csv", Owners = "selected", Tables = tables };
        await Assert.That(settings.Validate().Successful).IsEqualTo(valid);
    }

    [Test]
    public async Task Init_WorkbookReviewOptions_RequireWorkbook()
    {
        await Assert.That(new UserMappingInitSettings { Output = "draft.csv", Roles = true }.Validate().Successful).IsFalse();
        await Assert.That(new UserMappingInitSettings { Output = "draft.csv", Teams = true }.Validate().Successful).IsFalse();
        await Assert.That(new UserMappingInitSettings { Output = "draft.csv", BusinessUnit = true }.Validate().Successful).IsFalse();
        await Assert.That(new UserMappingInitSettings
            { Output = "draft.xlsx", Format = "xlsx", Roles = true, Teams = true, BusinessUnit = true }.Validate().Successful).IsTrue();
    }

    [Test]
    public async Task Export_RequiresSupportedInputAndExactOutputName()
    {
        await Assert.That(new UserMappingExportSettings { Input = "draft.xlsx", Output = "usermapping.csv" }.Validate().Successful).IsTrue();
        await Assert.That(new UserMappingExportSettings { Input = "draft.xlsm", Output = "usermapping.csv" }.Validate().Successful).IsTrue();
        await Assert.That(new UserMappingExportSettings { Input = "draft.xls", Output = "usermapping.csv" }.Validate().Successful).IsFalse();
        await Assert.That(new UserMappingExportSettings { Input = "draft.csv", Output = "UserMapping.csv" }.Validate().Successful).IsFalse();
    }
}
