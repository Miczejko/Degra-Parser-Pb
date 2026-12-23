using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json.Serialization;

namespace degra.parser
{
    public record Schedule(
        string? Title,
        string? UpdatedAt,
        List<TimePeriod> TimeSlots, 
        List<GroupNode> Groups,      
        List<ClassEntry> Entries,
        List<string> Warnings);


    public record TimePeriod(int Number, string Start, string End, List<TimeRange> Units);

    public record TimeRange(string Start, string End);

    public record GroupNode(string Name, string Category, string? Parent, List<string> Children);

    public record ClassEntry(
        // Serialized as an English name ("Monday"), not a number: readable in JSON, and no confusion
        // between .NET numbering (Sunday = 0) and ISO numbering (Sunday = 7).
        [property: JsonConverter(typeof(JsonStringEnumConverter<DayOfWeek>))] DayOfWeek Day,
        string Start,
        string End,
        string Subject,
        string? SubjectShort,
        string Type,
        string? Room,
        string? Teacher,
        string? Group,
        // Which weeks the class takes place in: a full block is Every, a triangle is WeekI or WeekII.
        WeekPattern WeekPattern);

    /// <summary>
    /// Weeks a class takes place in. Serialized by name ("WeekI"). Every is the default, so JSON without
    /// the field reads as a weekly class.
    /// </summary>
    [JsonConverter(typeof(JsonStringEnumConverter<WeekPattern>))]
    public enum WeekPattern
    {
        Every,
        WeekI,
        WeekII,
    }

    /// <summary>Options that change how a PDF is read.</summary>
    public record ParseOptions
    {
        public static ParseOptions Default { get; } = new();

        /// <summary>
        /// Week of the top-left triangle in a split cell; the bottom-right triangle is the other week.
        /// Must be WeekI or WeekII.
        /// </summary>
        public WeekPattern TopLeftTriangleWeek { get; init; } = WeekPattern.WeekI;

        internal WeekPattern BottomRightTriangleWeek =>
            TopLeftTriangleWeek == WeekPattern.WeekI ? WeekPattern.WeekII : WeekPattern.WeekI;
    }


    internal record Box(double Left, double Top, double Right, double Bottom)
    {
        public double Width => Right - Left;
        public double Height => Bottom - Top;
        public double CenterX => (Left + Right) / 2;
        public double CenterY => (Top + Bottom) / 2;
        public bool Contains(double x, double y, double tol = 0.5) =>
            x >= Left - tol && x <= Right + tol && y >= Top - tol && y <= Bottom + tol;
    }

    internal record TextRun(string Text, Box Box);

    internal record TimeSlot(int Day, string Start, string End, Box Box);

    internal record HeaderColumn(string Label, string Category, Box Box);

    internal record CellText(string Subject, string? Short, string Type, string? Room, string? Teacher);

    /// <summary>
    /// How a cell is drawn: a full rectangle, two triangles (a class in each week type),
    /// or one triangle with the other half empty (a class in one week type only).
    /// </summary>
    internal enum BlockShape
    {
        Full,
        Split,
        TopLeftOnly,
        BottomRightOnly,
    }

    internal class Block(Box box, BlockShape shape)
    {
        public Box Box { get; } = box;
        public BlockShape Shape { get; } = shape;
        public bool IsSplit => Shape == BlockShape.Split;
        // A split cell has two parts: [0] top-left half, [1] bottom-right half. Every other cell has one.
        public List<TextRun>[] Parts { get; } = shape == BlockShape.Split ? [[], []] : [[]];

        public WeekPattern WeekOf(int part, ParseOptions options) => Shape switch
        {
            BlockShape.Full => WeekPattern.Every,
            BlockShape.TopLeftOnly => options.TopLeftTriangleWeek,
            BlockShape.BottomRightOnly => options.BottomRightTriangleWeek,
            _ => part == 0 ? options.TopLeftTriangleWeek : options.BottomRightTriangleWeek,
        };

        public override string ToString() => $"Block(Shape={Shape}, Parts=[{string.Join(", ", Parts[0].Select(p => p.Text))}])";
    }
}
