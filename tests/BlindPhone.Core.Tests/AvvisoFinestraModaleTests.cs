using BlindPhone.Core.Domain;
using BlindPhone.Core.Services;
using Xunit;

namespace BlindPhone.Core.Tests;

/// <summary>
/// Verifica che cosa si dice quando una finestra modale tiene bloccata la postazione.
/// </summary>
/// <remarks>
/// Con una finestra modale aperta la postazione è disabilitata: CONTROL+MAIUSC+B e la
/// chiamata entrante portano avanti la modale invece della postazione, e lo dicono. Alla
/// chiamata entrante la frase deve dare il tasto che risponde comunque, e non quello che
/// non arriva.
/// </remarks>
public sealed class AvvisoFinestraModaleTests
{
    [Fact]
    public void PerLaPostazioneDiceQualeFinestraEComeUscirne()
    {
        var avviso = AvvisoFinestraModale.PerLaPostazione("BlindPhone - account SIP");

        Assert.Equal("E' aperta la finestra BlindPhone - account SIP: chiudila per tornare alla postazione", avviso);
    }

    [Fact]
    public void AllaChiamataEntranteDaLaScorciatoiaGlobaleDiRisposta()
    {
        var profilo = HotkeyProfile.CreateDefault();
        var globale = profilo.Get(HotkeyCommand.Answer, HotkeyScope.Global)!.SpeechText;

        var avviso = AvvisoFinestraModale.AllaChiamataEntrante("BlindPhone - segnala un problema", profilo);

        Assert.Contains("BlindPhone - segnala un problema", avviso, StringComparison.Ordinal);
        Assert.Contains($"rispondi con {globale}", avviso, StringComparison.Ordinal);
    }

    [Fact]
    public void AllaChiamataEntranteNonNominaIlTastoLocale()
    {
        // F2 e' proprio il tasto che non arriva: la postazione e' disabilitata.
        var profilo = HotkeyProfile.CreateDefault();
        var locale = profilo.Get(HotkeyCommand.Answer, HotkeyScope.Local)!.SpeechText;
        var globale = profilo.Get(HotkeyCommand.Answer, HotkeyScope.Global)!.SpeechText;

        var avviso = AvvisoFinestraModale.AllaChiamataEntrante("Impostazioni BlindPhone", profilo);

        // Il nome del tasto locale sta dentro quello globale ("Control Maiusc F2" contiene
        // "F2"): si controlla che non compaia da solo.
        Assert.DoesNotContain(locale, avviso.Replace(globale, string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
    }

    [Fact]
    public void SenzaScorciatoiaGlobaleDiceSoloQualeFinestraChiudere()
    {
        var profilo = HotkeyProfile.CreateDefault();
        profilo.Remove(HotkeyCommand.Answer, HotkeyScope.Global);

        var avviso = AvvisoFinestraModale.AllaChiamataEntrante("BlindPhone - account SIP", profilo);

        Assert.Equal("E' aperta la finestra BlindPhone - account SIP: chiudila per rispondere dalla postazione", avviso);
    }

    [Fact]
    public void SegueLaRimappaturaDellOperatore()
    {
        var profilo = HotkeyProfile.CreateDefault();
        profilo.Set(new HotkeyBinding(
            HotkeyCommand.Answer, "F4", HotkeyModifiers.Control | HotkeyModifiers.Alt, HotkeyScope.Global));

        var avviso = AvvisoFinestraModale.AllaChiamataEntrante("Impostazioni BlindPhone", profilo);

        Assert.Contains(
            profilo.Get(HotkeyCommand.Answer, HotkeyScope.Global)!.SpeechText,
            avviso,
            StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void SenzaTitoloParlaDiUnaFinestraDiBlindPhone(string? titolo)
    {
        // Meglio una frase generica che «la finestra :», che lo screen reader leggerebbe
        // come un errore.
        Assert.StartsWith("E' aperta una finestra di BlindPhone:", AvvisoFinestraModale.PerLaPostazione(titolo), StringComparison.Ordinal);
        Assert.StartsWith(
            "E' aperta una finestra di BlindPhone:",
            AvvisoFinestraModale.AllaChiamataEntrante(titolo, HotkeyProfile.CreateDefault()),
            StringComparison.Ordinal);
    }

    [Fact]
    public void NonDiceCheLaChiamataEPersa()
    {
        // Arriva mentre il telefono squilla: deve spiegare perche' F2 non basta, senza far
        // credere che la chiamata sia caduta.
        var avviso = AvvisoFinestraModale.AllaChiamataEntrante("Impostazioni BlindPhone", HotkeyProfile.CreateDefault());

        Assert.DoesNotContain("persa", avviso, StringComparison.OrdinalIgnoreCase);
    }
}
