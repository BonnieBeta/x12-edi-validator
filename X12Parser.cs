namespace X12Validator;

/// <summary>
/// One X12 segment, for example "BEG*00*SA*PO12345**20261130".
/// Id is the segment name ("BEG"); Elements holds the values after it.
/// </summary>
public class Segment
{
    public string Id { get; }
    public string[] Elements { get; }
    public int Position { get; }   // 1-based line number in the file

    public Segment(string id, string[] elements, int position)
    {
        Id = id;
        Elements = elements;
        Position = position;
    }

    /// <summary>
    /// Gets an element by its X12 number. BEG03 = Element(3).
    /// Returns "" if the element is not there, so callers never crash.
    /// </summary>
    public string Element(int number) =>
        number >= 1 && number <= Elements.Length ? Elements[number - 1] : "";

    public override string ToString() => Id + "*" + string.Join("*", Elements);
}

/// <summary>
/// Reads a raw X12 file and splits it into segments.
/// </summary>
public static class X12Parser
{
    /// <summary>
    /// The ISA segment is always exactly 106 characters, so the delimiters
    /// are always in the same spots:
    ///   character 4   (index 3)   = element separator      (usually *)
    ///   character 105 (index 104) = component separator    (usually > or :)
    ///   character 106 (index 105) = segment terminator     (usually ~)
    /// That is how real EDI translators figure out the delimiters.
    /// </summary>
    public static (char element, char component, char segment) DetectDelimiters(string raw)
    {
        if (raw.Length < 106 || !raw.StartsWith("ISA"))
            throw new FormatException("File does not start with a valid 106-character ISA segment.");

        return (raw[3], raw[104], raw[105]);
    }

    public static List<Segment> Parse(string raw)
    {
        // Line breaks are often added to make files readable; they are not part of the data.
        raw = raw.Replace("\r", "").Replace("\n", "");

        var (elementSep, _, segmentSep) = DetectDelimiters(raw);

        var segments = new List<Segment>();
        int position = 0;

        foreach (var text in raw.Split(segmentSep))
        {
            if (string.IsNullOrWhiteSpace(text)) continue;

            position++;
            var parts = text.Split(elementSep);
            segments.Add(new Segment(parts[0].Trim(), parts.Skip(1).ToArray(), position));
        }

        return segments;
    }
}
