using BlindPhone.Core.Domain;
using Xunit;

namespace BlindPhone.Core.Tests;

/// <summary>
/// Verifica la regola unica degli interni: almeno una cifra, non più cifre della
/// soglia, niente più davanti.
/// </summary>
/// <remarks>
/// Gli esempi sono quelli dell'analisi (docs/ANALISI-RUBRICA-PERSONALE.md, §5.1), con
/// la soglia a 3 della postazione che l'ha chiesta. Trasferimento, suoneria e annuncio
/// chiedono tutti qui: un esito diverso fra loro per lo stesso numero non è più
/// possibile.
/// </remarks>
public sealed class RegolaDegliInterniTests
{
    [Theory]
    [InlineData("201", true)]
    [InlineData("1", true)]
    [InlineData("20 1", true)]
    [InlineData("*201", true)]
    [InlineData("1234", false)]
    [InlineData("+39 06 1234567", false)]
    [InlineData("0612345678", false)]
    [InlineData("3331234567", false)]
    [InlineData("+201", false)]
    [InlineData(" +201", false)]
    [InlineData("anonymous", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void ConLaSogliaATre(string? numero, bool interno)
    {
        Assert.Equal(interno, InternalNumbers.IsInternal(numero, 3));
    }

    [Theory]
    [InlineData("12345", true)]
    [InlineData("123456", false)]
    public void LaSogliaDiPartenzaEDiCinqueCifre(string numero, bool interno)
    {
        Assert.Equal(5, InternalNumbers.DefaultMaxLength);
        Assert.Equal(interno, InternalNumbers.IsInternal(numero, InternalNumbers.DefaultMaxLength));
    }
}
