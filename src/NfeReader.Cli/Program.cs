using System.Globalization;
using NfeReader;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

var csv = args.Contains("--csv");
var paths = args.Where(a => a != "--csv").ToList();
if (paths.Count == 0)
{
    Console.Error.WriteLine("Usage: NfeReader.Cli <file-or-folder>... [--csv]");
    return 2;
}

IEnumerable<string> Expand(string path) =>
    Directory.Exists(path) ? Directory.EnumerateFiles(path, "*.xml").Order() : [path];
var files = paths.SelectMany(Expand);
var problems = 0;
if (csv) Console.WriteLine("key;number;issued;issuer;item;code;description;ncm;cfop;quantity;unit_price;total");

foreach (var file in files)
{
    try
    {
        using var stream = File.OpenRead(file);
        var nfe = Invoice.Load(stream);
        var found = nfe.FindProblems().ToList();
        problems += found.Count;

        if (csv)
        {
            foreach (var i in nfe.Items)
                Console.WriteLine(string.Join(';', nfe.Key, nfe.Number, nfe.IssuedAt.ToString("yyyy-MM-dd"), Cell(nfe.Issuer.Name),
                    i.Number, Cell(i.Code), Cell(i.Description), i.Ncm, i.Cfop, i.Quantity, i.UnitPrice, i.Total));
        }
        else
        {
            Console.WriteLine($"NF-e {nfe.Number} | {nfe.IssuedAt:yyyy-MM-dd} | {nfe.Issuer.Name} | {nfe.Items.Count} items | R$ {nfe.Totals.Invoice:N2}");
        }
        foreach (var problem in found) Console.Error.WriteLine($"  ! {Path.GetFileName(file)}: {problem}");
    }
    catch (Exception e) when (e is FormatException or IOException or UnauthorizedAccessException)
    {
        problems++;
        Console.Error.WriteLine($"  ! {Path.GetFileName(file)}: {e.Message}");
    }
}
return problems == 0 ? 0 : 1;

// Quotes separators, and stops Excel from running text that starts like a formula.
static string Cell(string text)
{
    if (text.Length > 0 && "=+-@".Contains(text[0])) text = "'" + text;
    return text.IndexOfAny([';', '"', '\n']) < 0 ? text : $"\"{text.Replace("\"", "\"\"")}\"";
}
