using System.Collections.Generic;
using System.IO;

namespace LexAudit.Application.Interfaces;

/// <param name="Text">The line in reading order, for right-to-left text too.</param>
/// <param name="StartsBlock">True when a clearly larger gap than usual separates this line from the one above it.</param>
public record TextLine(string Text, int Page, bool StartsBlock);

public record ExtractedDocument(int PageCount, IReadOnlyList<TextLine> Lines);

public interface IPdfExtractor
{
    /// <summary>Reads the text of a PDF. An unreadable file gives a document with no pages.</summary>
    ExtractedDocument Extract(Stream pdfStream);
}
