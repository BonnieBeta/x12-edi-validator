# X12 EDI Validator

A small C# command-line tool that reads a raw ANSI X12 EDI file, breaks it into readable segments, and checks it for the errors that most often cause trading partners to reject a file.

I built this to automate the checks I do by hand as an EDI analyst when an 850 or 810 comes back rejected: matching control numbers, segment counts, required segments, and invoice totals.

## What it checks

**Envelope (every transaction set)**
- Detects the delimiters automatically from the 106-character ISA segment
- ISA13 matches IEA02 (interchange control number)
- IEA01 matches the number of GS functional groups
- GS06 matches GE02 (group control number)
- GE01 matches the number of ST transaction sets
- ST02 matches SE02 (transaction set control number)
- SE01 matches the actual segment count from ST through SE

**Content**
- Required segments by transaction set (850, 855, 856, 810, 846, 997)
- **850 Purchase Order:** CTT01 line count matches the number of PO1 lines
- **810 Invoice:** TDS01 total matches the sum of IT1 quantity × unit price

## Example output

```
File: 810_bad.edi
Delimiters: element '*'  component '>'  segment '~'
Sender:   SAMPLEMFG
Receiver: ABCSUPPLY
Transaction: 810 Invoice (control # 0002)

RESULT: FAILED - 3 error(s):
  - Interchange control number mismatch: ISA13 = 000002002, IEA02 = 000002003.
  - 810 (ST02 0002): SE01 says 7 segments, but there are 8 (ST through SE).
  - 810 (ST02 0002): TDS01 total is $900.00, but the IT1 lines add up to $864.00.
```

## How to run it

1. Install the free [.NET 8 SDK](https://dotnet.microsoft.com/download).
2. Open a terminal in this folder.
3. Run:

```
dotnet run -- samples/810_good.edi
dotnet run -- samples/810_bad.edi
```

## Sample files

All sample data is made up (fictional companies "ABC Supply" and "Sample Manufacturing"). No real trading partner data is used.

| File | What it shows |
| --- | --- |
| `samples/850_good.edi` | A clean purchase order |
| `samples/850_bad.edi` | Missing CTT segment and an ST/SE control number mismatch |
| `samples/810_good.edi` | A clean invoice for that PO |
| `samples/810_bad.edi` | Wrong invoice total, wrong SE count, and an ISA/IEA mismatch |

## How the code is organized

- `X12Parser.cs` reads the file, finds the delimiters, and splits it into segments
- `X12Checker.cs` runs the validation rules
- `Program.cs` prints the breakdown and the results

## Ideas for next versions

- Compare an 810 against its 850 (quantities, prices, and units of measure; for example, line 2 of `810_bad.edi` invoices in EA when the PO ordered CA)
- Generate a 997 Functional Acknowledgment for each file
- Convert X12 to JSON for API and Azure Logic Apps integrations
- Add 856 ASN hierarchy (HL) checks
