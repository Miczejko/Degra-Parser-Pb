using degra.parser;
using degra_parser_api.Domain;

namespace api.UnitTests;

public class ClassKeyTests
{
    private static readonly ClassKey Reference = ClassKey.From("Bazy danych", "Laboratorium", "L 3");

    // --- Same class written differently -> same key ---

    [Theory]
    [InlineData("  Bazy danych  ")]   // spaces at the edges
    [InlineData("Bazy    danych")]    // several spaces inside
    [InlineData("Bazy\tdanych")]      // tab
    [InlineData("Bazy\u00A0danych")]  // non-breaking space, common in PDF text
    [InlineData("BAZY DANYCH")]       // upper case
    [InlineData("bazy danych")]       // lower case
    public void Same_subject_written_differently_gives_same_key(string subject)
    {
        Assert.Equal(Reference, ClassKey.From(subject, "Laboratorium", "L 3"));
    }

    [Fact]
    public void Type_and_group_are_normalized_too()
    {
        Assert.Equal(Reference, ClassKey.From("Bazy danych", " LABORATORIUM ", "l  3"));
    }

    [Fact]
    public void Polish_letters_are_case_insensitive()
    {
        Assert.Equal(
            ClassKey.From("Język angielski", "Wykład", null),
            ClassKey.From("JĘZYK ANGIELSKI", "WYKŁAD", null));
    }

    [Fact]
    public void Composed_and_decomposed_unicode_give_same_key()
    {
        // "ę" as one code point vs "e" + combining ogonek: PDF text extraction can return either.
        Assert.Equal(
            ClassKey.From("J\u0119zyk angielski", "Lektorat", null),
            ClassKey.From("Je\u0328zyk angielski", "Lektorat", null));
    }

    // --- Different class -> different key ---

    [Fact]
    public void Different_type_gives_different_key()
    {
        Assert.NotEqual(Reference, ClassKey.From("Bazy danych", "Wykład", "L 3"));
    }

    [Fact]
    public void Different_group_gives_different_key()
    {
        Assert.NotEqual(Reference, ClassKey.From("Bazy danych", "Laboratorium", "L 4"));
    }

    [Fact]
    public void Different_subject_gives_different_key()
    {
        Assert.NotEqual(Reference, ClassKey.From("Bazy danych 2", "Laboratorium", "L 3"));
    }

    [Fact]
    public void Missing_group_differs_from_group_for_everyone()
    {
        Assert.NotEqual(
            ClassKey.From("Systemy mobilne", "Wykład", null),
            ClassKey.From("Systemy mobilne", "Wykład", "Wszyscy"));
    }

    [Fact]
    public void Missing_group_equals_empty_group()
    {
        Assert.Equal(
            ClassKey.From("Systemy mobilne", "Wykład", null),
            ClassKey.From("Systemy mobilne", "Wykład", ""));
    }

    [Fact]
    public void Separator_keeps_parts_apart()
    {
        // Without a separator both would hash "A BC" and collide.
        Assert.NotEqual(ClassKey.From("A B", "C", null), ClassKey.From("A", "B C", null));
    }

    // --- Fields outside the key do not change it (ADR-003) ---

    [Fact]
    public void Day_time_room_teacher_and_week_pattern_do_not_change_key()
    {
        var monday = new ClassEntry(DayOfWeek.Monday, "08:30", "10:00", "Bazy danych", "BD",
            "Laboratorium", "A1", "dr Kowalski", "L 3", WeekPattern.Every);
        var friday = new ClassEntry(DayOfWeek.Friday, "14:00", "15:30", "Bazy danych", null,
            "Laboratorium", "B5", "dr Nowak", "L 3", WeekPattern.WeekII);

        Assert.Equal(ClassKey.From(monday), ClassKey.From(friday));
        Assert.Equal(Reference, ClassKey.From(monday));
    }

    // --- Format ---

    [Fact]
    public void Key_is_16_lowercase_hex_characters()
    {
        Assert.Matches("^[0-9a-f]{16}$", Reference.Value);
    }

    // --- Fixed values ---

    // These values were computed outside this code (Python: NFC, collapse whitespace, upper case,
    // join with "|", SHA-256 of UTF-8, first 16 hex chars). If this test fails, the key function
    // changed: every class_key stored in notes, series_rules and schedule_changes is now wrong and
    // needs a data migration (ADR-003, docs/04 §4.4 A). Do not just update the expected values.
    [Theory]
    [InlineData("SYSTEMY MOBILNE", "Wykład", "W 1", "c6d31d13b5c83329")]       // isi5.pdf
    [InlineData("Język angielski", "Lektorat", null, "74ba3809b8d7e49a")]      // isi5.pdf, no group
    [InlineData("PZ1", "Projekt", "Ps 3", "223e1a3db53d8b50")]                 // isi5.pdf
    public void Key_function_has_not_changed(string subject, string type, string? group, string expected)
    {
        Assert.Equal(expected, ClassKey.From(subject, type, group).Value);
    }
}
