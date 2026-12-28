using System.Globalization;
using System.Text;
using Xunit;

namespace NfeReader.Tests;

public class InvoiceTests
{
    private static string Sample(string name)
    {
        // Works from the test output folder, wherever the repository is.
        for (var dir = new DirectoryInfo(Directory.GetCurrentDirectory()); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "samples", name)))
                return File.ReadAllText(Path.Combine(dir.FullName, "samples", name));
        throw new FileNotFoundException(name);
    }

    private static Invoice Load(string xml) => Invoice.Load(new MemoryStream(Encoding.UTF8.GetBytes(xml)));

    [Fact]
    public void Reads_the_whole_invoice()
    {
        var nfe = Load(Sample("good.xml"));
        Assert.Equal(1234, nfe.Number);
        Assert.Equal("FORNECEDOR FICTICIO LTDA", nfe.Issuer.Name);
        Assert.Equal("SP", nfe.Recipient!.State);
        Assert.Equal(18.90m, nfe.Items[0].UnitPrice);
        Assert.Equal(229.00m, nfe.Totals.Invoice);
        Assert.Empty(nfe.FindProblems());
    }

    [Fact]
    public void Finds_every_problem()
    {
        var problems = Load(Sample("with-problems.xml")).FindProblems().ToList();
        Assert.Equal(3, problems.Count);
        Assert.Contains("protocol", problems[0]);
        Assert.Contains("item 2", problems[1]);
        Assert.Contains("224.00", problems[2]);
    }

    [Theory]
    [InlineData("pt-BR")]
    [InlineData("en-US")]
    public void Messages_do_not_change_with_the_machine_language(string culture)
    {
        var before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo(culture);
        try
        {
            Assert.Contains("224.00", Load(Sample("with-problems.xml")).FindProblems().Last());
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Fact]
    public void Notices_a_key_from_another_invoice()
    {
        var xml = Sample("good.xml").Replace("<nNF>1234</nNF>", "<nNF>9</nNF>");
        Assert.Contains("another invoice", Assert.Single(Load(xml).FindProblems()));
    }

    [Fact]
    public void Notices_a_typo_in_the_key() => Assert.False(AccessKey.IsValid(new string('1', 44)));

    [Fact]
    public void Works_without_a_recipient_or_optional_totals()
    {
        var xml = Sample("good.xml").Replace("<vSeg>0.00</vSeg>", "");
        xml = xml[..xml.IndexOf("<dest>")] + xml[(xml.IndexOf("</dest>") + 7)..];
        Assert.Null(Load(xml).Recipient);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not xml")]
    [InlineData("<a/>")]
    [InlineData("<!DOCTYPE a [<!ENTITY x SYSTEM \"file:///etc/passwd\">]><a>&x;</a>")]
    public void Refuses_other_files_with_a_clear_error(string xml) =>
        Assert.Throws<FormatException>(() => Load(xml));
}
