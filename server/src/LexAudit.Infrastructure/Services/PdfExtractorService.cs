using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LexAudit.Application.Interfaces;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;

namespace LexAudit.Infrastructure.Services;

/// <summary>
/// Rebuilds lines from the position of each letter. PDF files store Arabic in the order it is drawn,
/// so taking the text as stored gives reversed words, and side-by-side columns come out mixed together.
/// </summary>
public class PdfExtractorService : IPdfExtractor
{
    private const double ColumnGap = 1.5;   // in font sizes: a wider gap separates two segments of a line
    private const double BlockGap = 1.35;   // in usual line distances: a wider gap starts a new block

    public ExtractedDocument Extract(Stream pdfStream)
    {
        try
        {
            using var document = PdfDocument.Open(pdfStream);
            var lines = new List<TextLine>();
            foreach (var page in document.GetPages())
            {
                lines.AddRange(ReadPage(page));
            }

            return new ExtractedDocument(document.NumberOfPages, lines);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return new ExtractedDocument(0, Array.Empty<TextLine>());
        }
    }

    private static IEnumerable<TextLine> ReadPage(Page page)
    {
        // Rotated text is almost always a watermark or a margin stamp
        var letters = page.Letters.Where(l => l.TextOrientation == TextOrientation.Horizontal).ToList();
        var segments = GroupByBaseline(letters).SelectMany(SplitAtWideGaps).ToList();

        foreach (var column in SplitColumns(segments, page.Width))
        {
            var rightToLeft = BidiText.IsRightToLeft(column.SelectMany(s => s.Glyphs));
            var rows = column
                .GroupBy(s => s.Row)
                .Select(row => row.ToList())
                .OrderByDescending(row => row[0].Baseline)
                .ToList();

            var distances = rows.Zip(rows.Skip(1), (a, b) => a[0].Baseline - b[0].Baseline).Order().ToList();
            // The lower quartile is the distance inside a paragraph even when most paragraphs are one line long
            var usual = distances.Count == 0 ? 0 : distances[distances.Count / 4];

            for (var i = 0; i < rows.Count; i++)
            {
                var text = BidiText.ToReadingOrder(rows[i].SelectMany(s => s.Glyphs).OrderBy(g => g.Left).ToList(), rightToLeft);
                if (text.Length == 0) continue;

                var startsBlock = i > 0 && rows[i - 1][0].Baseline - rows[i][0].Baseline > usual * BlockGap;
                yield return new TextLine(text, page.Number, startsBlock);
            }
        }
    }

    private static List<List<Letter>> GroupByBaseline(List<Letter> letters)
    {
        var rows = new List<List<Letter>>();
        foreach (var letter in letters.OrderByDescending(l => l.StartBaseLine.Y))
        {
            var row = rows.LastOrDefault();
            if (row != null && row[0].StartBaseLine.Y - letter.StartBaseLine.Y < Size(letter) * 0.4)
            {
                row.Add(letter);
            }
            else
            {
                rows.Add(new List<Letter> { letter });
            }
        }

        return rows;
    }

    private static IEnumerable<Segment> SplitAtWideGaps(List<Letter> row, int rowIndex)
    {
        Segment? current = null;
        foreach (var letter in row.Where(l => !string.IsNullOrWhiteSpace(l.Value)).OrderBy(Left))
        {
            if (current != null && Left(letter) - current.Right > Size(letter) * ColumnGap)
            {
                yield return current;
                current = null;
            }

            current ??= new Segment(rowIndex, row[0].StartBaseLine.Y);
            current.Glyphs.Add(new Glyph(letter.Value, Left(letter), Right(letter), Size(letter)));
            current.Right = Math.Max(current.Right, Right(letter));
        }

        if (current != null) yield return current;
    }

    /// <summary>Finds a vertical gap that splits the page in two, as in contracts with a language on each side.</summary>
    private static IEnumerable<List<Segment>> SplitColumns(List<Segment> segments, double pageWidth)
    {
        double? gutter = null;
        var fewestCrossing = int.MaxValue;
        for (var x = pageWidth * 0.3; x <= pageWidth * 0.7; x += 3)
        {
            var left = segments.Count(s => s.Right <= x);
            var right = segments.Count(s => s.Left >= x);
            var crossing = segments.Count - left - right;
            if (Math.Min(left, right) < 5 || Math.Min(left, right) < Math.Max(left, right) * 0.4) continue;
            if (crossing > segments.Count * 0.15 || crossing >= fewestCrossing) continue;
            fewestCrossing = crossing;
            gutter = x;
        }

        if (gutter == null) return [segments];

        // Lines that cross the gap, such as titles, keep their place between the parts of the columns
        var parts = new List<List<Segment>>();
        List<Segment> leftPart = [], rightPart = [];
        void Flush()
        {
            var rightFirst = BidiText.IsRightToLeft(rightPart.SelectMany(s => s.Glyphs))
                             && BidiText.IsRightToLeft(leftPart.SelectMany(s => s.Glyphs));
            parts.AddRange(rightFirst ? [rightPart, leftPart] : [leftPart, rightPart]);
            leftPart = [];
            rightPart = [];
        }

        foreach (var segment in segments)
        {
            if (segment.Right <= gutter) leftPart.Add(segment);
            else if (segment.Left >= gutter) rightPart.Add(segment);
            else
            {
                Flush();
                parts.Add([segment]);
            }
        }

        Flush();
        return parts.Where(p => p.Count > 0);
    }

    private static double Left(Letter l) => Math.Min(l.StartBaseLine.X, l.EndBaseLine.X);
    private static double Right(Letter l) => Math.Max(l.StartBaseLine.X, l.EndBaseLine.X);
    private static double Size(Letter l) => l.PointSize > 0 ? l.PointSize : Math.Max(l.BoundingBox.Height, 1);

    private sealed class Segment(int row, double baseline)
    {
        public int Row { get; } = row;
        public double Baseline { get; } = baseline;
        public List<Glyph> Glyphs { get; } = new();
        public double Left => Glyphs[0].Left;
        public double Right { get; set; } = double.MinValue;
    }
}
