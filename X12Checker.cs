namespace X12Validator;

/// <summary>
/// Runs the same envelope and content checks an EDI analyst does by hand
/// when a partner rejects a file.
/// </summary>
public static class X12Checker
{
    // Segments each transaction set must contain.
    // (A real map has many more rules; these are the common must-haves.)
    private static readonly Dictionary<string, (string Name, string[] Required)> TransactionRules = new()
    {
        ["850"] = ("Purchase Order",              new[] { "BEG", "PO1", "CTT" }),
        ["855"] = ("PO Acknowledgment",           new[] { "BAK" }),
        ["856"] = ("Advance Ship Notice",         new[] { "BSN", "HL" }),
        ["810"] = ("Invoice",                     new[] { "BIG", "IT1", "TDS" }),
        ["846"] = ("Inventory Inquiry/Advice",    new[] { "BIA", "LIN" }),
        ["997"] = ("Functional Acknowledgment",   new[] { "AK1", "AK9" }),
    };

    public static string DescribeTransaction(string code) =>
        TransactionRules.TryGetValue(code, out var rule) ? rule.Name : "Unknown transaction";

    public static List<string> Check(List<Segment> segments)
    {
        var errors = new List<string>();

        // ---------- Interchange envelope: ISA / IEA ----------
        var isa = segments.FirstOrDefault(s => s.Id == "ISA");
        var iea = segments.LastOrDefault(s => s.Id == "IEA");

        if (isa == null) { errors.Add("Missing ISA (interchange header)."); return errors; }
        if (iea == null) { errors.Add("Missing IEA (interchange trailer)."); return errors; }

        // ISA13 and IEA02 must be the same control number.
        if (isa.Element(13).Trim() != iea.Element(2).Trim())
            errors.Add($"Interchange control number mismatch: ISA13 = {isa.Element(13)}, IEA02 = {iea.Element(2)}.");

        // IEA01 = number of functional groups (GS segments).
        int gsCount = segments.Count(s => s.Id == "GS");
        if (iea.Element(1) != gsCount.ToString())
            errors.Add($"IEA01 says {iea.Element(1)} functional group(s), but the file has {gsCount}.");

        // ---------- Functional groups: GS / GE ----------
        foreach (var group in SplitBlocks(segments, "GS", "GE"))
        {
            var gs = group.First();
            var ge = group.Last();

            if (ge.Id != "GE") { errors.Add($"GS at line {gs.Position} has no matching GE trailer."); continue; }

            if (gs.Element(6) != ge.Element(2))
                errors.Add($"Group control number mismatch: GS06 = {gs.Element(6)}, GE02 = {ge.Element(2)}.");

            int stCount = group.Count(s => s.Id == "ST");
            if (ge.Element(1) != stCount.ToString())
                errors.Add($"GE01 says {ge.Element(1)} transaction set(s), but the group has {stCount}.");

            // ---------- Transaction sets: ST / SE ----------
            foreach (var txn in SplitBlocks(group, "ST", "SE"))
                CheckTransaction(txn, errors);
        }

        return errors;
    }

    private static void CheckTransaction(List<Segment> txn, List<string> errors)
    {
        var st = txn.First();
        var se = txn.Last();
        string code = st.Element(1);
        string label = $"{code} (ST02 {st.Element(2)})";

        if (se.Id != "SE") { errors.Add($"{label}: ST has no matching SE trailer."); return; }

        if (st.Element(2) != se.Element(2))
            errors.Add($"{label}: control number mismatch, ST02 = {st.Element(2)}, SE02 = {se.Element(2)}.");

        // SE01 = count of segments from ST through SE, inclusive.
        if (se.Element(1) != txn.Count.ToString())
            errors.Add($"{label}: SE01 says {se.Element(1)} segments, but there are {txn.Count} (ST through SE).");

        if (!TransactionRules.TryGetValue(code, out var rule))
        {
            errors.Add($"{label}: no rules defined for transaction set {code}; envelope checked only.");
            return;
        }

        foreach (var required in rule.Required)
            if (!txn.Any(s => s.Id == required))
                errors.Add($"{label}: required segment {required} is missing.");

        // 850: CTT01 (number of line items) must match the PO1 count.
        if (code == "850")
        {
            var ctt = txn.FirstOrDefault(s => s.Id == "CTT");
            int lines = txn.Count(s => s.Id == "PO1");
            if (ctt != null && ctt.Element(1) != lines.ToString())
                errors.Add($"{label}: CTT01 says {ctt.Element(1)} line item(s), but there are {lines} PO1 segments.");
        }

        // 810: TDS01 (total in cents, no decimal point) must equal the sum of IT1 lines.
        if (code == "810")
        {
            var tds = txn.FirstOrDefault(s => s.Id == "TDS");
            decimal lineTotal = 0;
            foreach (var it1 in txn.Where(s => s.Id == "IT1"))
            {
                // IT102 = quantity, IT104 = unit price
                if (decimal.TryParse(it1.Element(2), out var qty) && decimal.TryParse(it1.Element(4), out var price))
                    lineTotal += qty * price;
                else
                    errors.Add($"{label}: IT1 at line {it1.Position} has a non-numeric quantity or price.");
            }

            if (tds != null && decimal.TryParse(tds.Element(1), out var tdsCents))
            {
                decimal invoiceTotal = tdsCents / 100m;
                if (invoiceTotal != lineTotal)
                    errors.Add($"{label}: TDS01 total is {invoiceTotal:C}, but the IT1 lines add up to {lineTotal:C}.");
            }
        }
    }

    /// <summary>
    /// Splits a list of segments into blocks that start with startId and end with endId
    /// (for example GS...GE or ST...SE).
    /// </summary>
    private static List<List<Segment>> SplitBlocks(List<Segment> segments, string startId, string endId)
    {
        var blocks = new List<List<Segment>>();
        List<Segment>? current = null;

        foreach (var s in segments)
        {
            if (s.Id == startId) current = new List<Segment>();
            if (current == null) continue;

            current.Add(s);
            if (s.Id == endId) { blocks.Add(current); current = null; }
        }

        if (current != null) blocks.Add(current);   // block with no trailer: reported by caller
        return blocks;
    }
}
