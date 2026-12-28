using System.Globalization;
using System.Xml;
using System.Xml.Linq;

namespace NfeReader;

public sealed record Party(string Document, string Name, string? State);

public sealed record Item(int Number, string Code, string Description, string Ncm, string Cfop, decimal Quantity, decimal UnitPrice, decimal Total);

public sealed record Totals(
    decimal Products, decimal Discount, decimal Freight, decimal Insurance, decimal Other, decimal Icms, decimal Ipi, decimal Invoice);

public sealed record Invoice(
    string Key, int Number, int Series, DateTimeOffset IssuedAt, Party Issuer, Party? Recipient,
    IReadOnlyList<Item> Items, Totals Totals, bool Authorized)
{
    /// <summary>Reads an NF-e (model 55) XML, with or without the authorization protocol.</summary>
    public static Invoice Load(Stream stream)
    {
        // Invoices arrive by e-mail from anyone: no DTD and no external files.
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
        try
        {
            using var reader = XmlReader.Create(stream, settings);
            return From(XDocument.Load(reader));
        }
        catch (XmlException e)
        {
            throw new FormatException($"not a valid XML: {e.Message}", e);
        }
    }

    private static Invoice From(XDocument document)
    {
        XNamespace ns = "http://www.portalfiscal.inf.br/nfe";
        var info = document.Descendants(ns + "infNFe").FirstOrDefault()
                   ?? throw new FormatException("not an NF-e: infNFe is missing");
        var header = Child(info, "ide");
        var total = Child(Child(info, "total"), "ICMSTot");
        var id = info.Attribute("Id")?.Value ?? "";

        return new Invoice(
            Key: id.StartsWith("NFe", StringComparison.Ordinal) ? id[3..] : id,
            Number: (int)Number(header, "nNF"),
            Series: (int)Number(header, "serie"),
            IssuedAt: DateTimeOffset.TryParse(Text(header, "dhEmi"), CultureInfo.InvariantCulture, out var date)
                ? date : throw new FormatException("invalid dhEmi"),
            Issuer: ReadParty(Child(info, "emit"), "enderEmit"),
            Recipient: info.Element(ns + "dest") is { } dest ? ReadParty(dest, "enderDest") : null,
            Items: info.Elements(ns + "det").Select(ReadItem).ToList(),
            Totals: new Totals(
                Number(total, "vProd"), Number(total, "vDesc", 0), Number(total, "vFrete", 0), Number(total, "vSeg", 0),
                Number(total, "vOutro", 0), Number(total, "vICMS", 0), Number(total, "vIPI", 0), Number(total, "vNF")),
            // 100 = authorized, 150 = authorized after the deadline.
            Authorized: document.Descendants(ns + "infProt").FirstOrDefault()?.Element(ns + "cStat")?.Value is "100" or "150");

        XElement Child(XElement parent, string name) =>
            parent.Element(ns + name) ?? throw new FormatException($"{name} is missing in {parent.Name.LocalName}");

        string Text(XElement parent, string name) => Child(parent, name).Value.Trim();

        // Dots are decimals in the XML, whatever the computer's language is.
        decimal Number(XElement parent, string name, decimal? fallback = null) =>
            parent.Element(ns + name) is not { } element && fallback is { } value ? value
            : decimal.TryParse(Text(parent, name), NumberStyles.Number, CultureInfo.InvariantCulture, out var number) ? number
            : throw new FormatException($"{name} is not a number");

        Party ReadParty(XElement party, string address) => new(
            (party.Element(ns + "CNPJ") ?? party.Element(ns + "CPF") ?? party.Element(ns + "idEstrangeiro"))?.Value ?? "",
            party.Element(ns + "xNome")?.Value ?? "",
            party.Element(ns + address)?.Element(ns + "UF")?.Value);

        Item ReadItem(XElement item)
        {
            var product = Child(item, "prod");
            return new Item(
                int.Parse(item.Attribute("nItem")?.Value ?? "0", CultureInfo.InvariantCulture),
                Text(product, "cProd"), Text(product, "xProd"), Text(product, "NCM"), Text(product, "CFOP"),
                Number(product, "qCom"), Number(product, "vUnCom"), Number(product, "vProd"));
        }
    }

    /// <summary>Finds what would cause trouble later, before the invoice goes into the ERP.</summary>
    public IEnumerable<string> FindProblems()
    {
        if (!AccessKey.IsValid(Key)) yield return "access key: invalid check digit";
        else
        {
            if (Issuer.Document.PadLeft(14, '0') != Key[6..20]) yield return "access key: belongs to another issuer";
            if (Key[25..34] != Number.ToString("000000000", CultureInfo.InvariantCulture)) yield return "access key: belongs to another invoice number";
        }

        if (!Authorized) yield return "no authorization protocol: ask the supplier for the final XML";

        foreach (var item in Items)
            if (Math.Abs(item.Quantity * item.UnitPrice - item.Total) > 0.01m)
                yield return FormattableString.Invariant($"item {item.Number}: quantity x price is {item.Quantity * item.UnitPrice:0.00}, the invoice says {item.Total:0.00}");

        var sum = Items.Sum(i => i.Total);
        if (sum != Totals.Products) yield return FormattableString.Invariant($"items add up to {sum:0.00}, the total says {Totals.Products:0.00}");
    }
}
