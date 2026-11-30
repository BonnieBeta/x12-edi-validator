using System.Globalization;
using X12Validator;

// Show dollar amounts as US dollars no matter what computer runs this.
CultureInfo.CurrentCulture = new CultureInfo("en-US");

if (args.Length == 0)
{
    Console.WriteLine("Usage: dotnet run -- <path to X12 file>");
    Console.WriteLine("Example: dotnet run -- samples/810_good.edi");
    return 1;
}

string path = args[0];
if (!File.Exists(path))
{
    Console.WriteLine($"File not found: {path}");
    return 1;
}

List<Segment> segments;
try
{
    string raw = File.ReadAllText(path);
    var (elementSep, componentSep, segmentSep) = X12Parser.DetectDelimiters(raw.Replace("\r", "").Replace("\n", ""));
    segments = X12Parser.Parse(raw);

    Console.WriteLine($"File: {Path.GetFileName(path)}");
    Console.WriteLine($"Delimiters: element '{elementSep}'  component '{componentSep}'  segment '{segmentSep}'");
}
catch (FormatException ex)
{
    Console.WriteLine($"Could not read file: {ex.Message}");
    return 1;
}

// Summary of who sent what to whom.
var isa = segments.First(s => s.Id == "ISA");
Console.WriteLine($"Sender:   {isa.Element(6).Trim()}");
Console.WriteLine($"Receiver: {isa.Element(8).Trim()}");
foreach (var st in segments.Where(s => s.Id == "ST"))
    Console.WriteLine($"Transaction: {st.Element(1)} {X12Checker.DescribeTransaction(st.Element(1))} (control # {st.Element(2)})");

// Segment-by-segment breakdown, the way you would read it in a translator.
Console.WriteLine();
Console.WriteLine("Segments:");
foreach (var s in segments)
    Console.WriteLine($"  {s.Position,3}  {s}");

// Validation results.
var errors = X12Checker.Check(segments);
Console.WriteLine();
if (errors.Count == 0)
{
    Console.WriteLine("RESULT: PASSED - no errors found.");
    return 0;
}

Console.WriteLine($"RESULT: FAILED - {errors.Count} error(s):");
foreach (var e in errors)
    Console.WriteLine($"  - {e}");
return 2;
