using BlindPhone.Core.Domain;
using Xunit;

namespace BlindPhone.Core.Tests;

public sealed class SeparatoriNelNumeroTests
{
    [Theory]
    [InlineData("(06) 1234 5678", "0612345678")]
    [InlineData(" +39 (06) 12 34 ", "+390612" + "34")]
    [InlineData("333 123 4567", "3331234567")]
    [InlineData("0612345678", "0612345678")]
    public void Spazi_e_parentesi_si_tolgono_da_un_numero(string scritto, string atteso)
        => Assert.Equal(atteso.Replace(" ", ""), DialingRules.RemoveSpacesAndParentheses(scritto).Trim());

    [Theory]
    [InlineData("sip:mario rossi@centralino")]
    [InlineData("*21 (3)")]
    [InlineData("Mario (ufficio)")]
    public void Il_resto_non_si_tocca(string scritto)
        => Assert.Equal(scritto, DialingRules.RemoveSpacesAndParentheses(scritto));
}
