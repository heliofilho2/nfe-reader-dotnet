# NF-e reader for .NET

Reads Brazilian electronic invoices (NF-e, model 55) and points out problems before they reach the ERP. C#, no packages.

```bash
dotnet run --project src/NfeReader.Cli -- samples
```

```
NF-e 1234 | 2026-12-28 | FORNECEDOR FICTICIO LTDA | 2 items | R$ 229.00
NF-e 1235 | 2026-12-28 | FORNECEDOR FICTICIO LTDA | 2 items | R$ 229.00
  ! with-problems.xml: no authorization protocol: ask the supplier for the final XML
  ! with-problems.xml: item 2: quantity x price is 25.00, the invoice says 35.00
  ! with-problems.xml: items add up to 224.00, the total says 214.00
```

Point it at a folder to check a whole month. Add `--csv` to get one row per item, ready for a spreadsheet or an import.

## What it checks

- The access key: check digit, issuer and invoice number.
- The authorization protocol, since suppliers often send the XML without it.
- Quantity times price in each item, and the sum of the items.

The exit code is `1` when it finds a problem, so it fits in a script.

## In your code

```csharp
using var file = File.OpenRead("invoice.xml");
var nfe = Invoice.Load(file);
foreach (var problem in nfe.FindProblems()) Console.WriteLine(problem);
```

## Good to know

- Invoices come from strangers, so the reader refuses DTDs and external files.
- It does not check the digital signature and does not ask SEFAZ if the invoice was cancelled.
- The samples are made up.

MIT license.
