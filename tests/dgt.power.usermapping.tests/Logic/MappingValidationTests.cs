// SPDX-FileCopyrightText: DIGITALL Nature
// SPDX-License-Identifier: MS-RL

using dgt.power.usermapping.Logic;

namespace dgt.power.usermapping.tests.Logic;

public class MappingValidationTests
{
    [Test]
    public async Task Validate_ValidUpnsIncludingGuestIdentifiers_Succeeds()
    {
        var errors = MappingValidation.Validate([
            new MappingRow(2, "user@example.com", "guest_example.com#EXT#@tenant.example"),
            new MappingRow(3, "üser@example.com", "other@example.com")
        ]);
        await Assert.That(errors).IsEmpty();
    }

    [Test]
    public async Task Validate_MissingMalformedAndDuplicateValues_ReportsRows()
    {
        var errors = MappingValidation.Validate([
            new MappingRow(2, "user@example.com", ""),
            new MappingRow(3, "USER@example.com", "target@example.com"),
            new MappingRow(4, "no-at", "TARGET@example.com"),
            new MappingRow(5, "@example.com", "a@@example.com"),
            new MappingRow(6, "space @example.com", "target@")
        ]);

        await Assert.That(errors).Count().IsEqualTo(8);
        await Assert.That(errors).Contains("Row 2: Destination is required.");
        await Assert.That(errors).Contains("Row 3: Source duplicates row 2.");
        await Assert.That(errors).Contains("Row 4: Destination duplicates row 3.");
        await Assert.That(errors.Count(error => error.Contains("must be a UPN", StringComparison.Ordinal))).IsEqualTo(5);
    }
}
