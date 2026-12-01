using System.Xml.Linq;
using BlindPhone.App;
using BlindPhone.Core.Abstractions;
using BlindPhone.Core.Domain;
using Xunit;

namespace BlindPhone.Windows.Tests;

/// <summary>
/// Verifica i controlli dell'elaborazione del microfono nella scheda Audio delle
/// impostazioni.
/// </summary>
/// <remarks>
/// <para>
/// <b>Il difetto che si impedisce è silenzioso.</b> L'elenco dei livelli si carica per
/// <i>etichetta</i>: se un valore dell'elenco non corrisponde a nessun livello, la
/// ricerca ricade sulla prima voce, cioè «spenta», senza errori. Chi sceglie «forte»,
/// salva, riapre il pannello e lo ritrova su «spenta» non ha modo di capire se sia
/// stato salvato qualcosa. Le prove confrontano le etichette con i livelli veri, e
/// verificano che caricamento e salvataggio tocchino entrambi i controlli.
/// </para>
/// <para>
/// Come le altre prove sui file di interfaccia, leggono il sorgente e non aprono la
/// finestra: costruirla richiederebbe l'intera catena dei servizi.
/// </para>
/// </remarks>
public sealed class PannelloElaborazioneMicrofonoTests
{
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";
    private static readonly XNamespace P = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    private static string Percorso(string file)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            var candidato = Path.Combine(directory.FullName, "src", "BlindPhone.App", file);
            if (File.Exists(candidato)) return candidato;

            directory = directory.Parent;
        }

        throw new FileNotFoundException($"{file} non trovato");
    }

    private static XDocument Finestra() => XDocument.Load(Percorso("SettingsWindow.xaml"));

    private static XElement Nominato(XDocument documento, string nome)
        => documento.Descendants().Single(e => (string?)e.Attribute(X + "Name") == nome);

    [Fact]
    public void IControlliStannoNellaSchedaAudio()
    {
        var documento = Finestra();
        var scheda = Nominato(documento, "AudioTab");

        Assert.Contains(Nominato(documento, "MicAutoGain"), scheda.Descendants());
        Assert.Contains(Nominato(documento, "MicNoiseSuppression"), scheda.Descendants());
        Assert.Contains(Nominato(documento, "MicProcessingHint"), scheda.Descendants());
    }

    [Fact]
    public void LeVociDellElencoCorrispondonoAiLivelliVeri()
    {
        var elenco = Nominato(Finestra(), "MicNoiseSuppression");

        var tag = elenco.Elements(P + "ComboBoxItem").Select(i => (string?)i.Attribute("Tag")).ToList();

        // Stesso insieme e stesso ordine: la prima voce e' quella su cui si ricade
        // quando una ricerca non trova niente, e deve essere «spenta».
        Assert.Equal(Enum.GetNames<NoiseSuppressionLevel>(), tag);
        Assert.Equal(nameof(NoiseSuppressionLevel.Off), tag[0]);
    }

    [Fact]
    public void OgniControlloHaUnNomeAccessibileEUnaSpiegazione()
    {
        var documento = Finestra();

        foreach (var nome in new[] { "MicAutoGain", "MicNoiseSuppression" })
        {
            var controllo = Nominato(documento, nome);

            Assert.False(
                string.IsNullOrWhiteSpace((string?)controllo.Attribute("AutomationProperties.Name")),
                $"{nome} non ha un nome accessibile");

            Assert.False(
                string.IsNullOrWhiteSpace((string?)controllo.Attribute("AutomationProperties.HelpText")),
                $"{nome} non ha una spiegazione");
        }
    }

    [Fact]
    public void LElencoHaLEtichettaCollegata()
    {
        var documento = Finestra();

        var etichetta = documento.Descendants(P + "Label")
            .SingleOrDefault(l => ((string?)l.Attribute("Target"))?.Contains("MicNoiseSuppression", StringComparison.Ordinal) == true);

        // Senza il collegamento lo screen reader legge l'elenco senza dire a che cosa
        // serve, e il tasto di accesso dell'etichetta non porta da nessuna parte.
        Assert.NotNull(etichetta);
    }

    [Fact]
    public void IlCommentoDelleScelteEUnaRegioneDinamica()
    {
        var commento = Nominato(Finestra(), "MicProcessingHint");

        // Come i commenti degli altri controlli: l'effetto della scelta si sente a ogni
        // cambio senza spostare il cursore.
        Assert.Equal("Polite", (string?)commento.Attribute("AutomationProperties.LiveSetting"));
    }

    [Fact]
    public void LeDueFunzioniNonSonoAccesePerImpostazionePredefinita()
    {
        var casella = Nominato(Finestra(), "MicAutoGain");

        // Spenta di partenza, e la scheda non puo' dire il contrario: l'impostazione e'
        // la verita', il pannello la rispecchia.
        Assert.Null(casella.Attribute("IsChecked"));
    }

    [Fact]
    public void CaricamentoESalvataggioToccanoEntrambiIControlli()
    {
        var codice = File.ReadAllText(Percorso("SettingsWindow.xaml.cs"));

        // Caricamento
        Assert.Contains("MicAutoGain.IsChecked = settings.MicrophoneProcessing.AutoGain", codice, StringComparison.Ordinal);
        Assert.Contains("SelectByTag(MicNoiseSuppression", codice, StringComparison.Ordinal);

        // Salvataggio
        Assert.Contains("AutoGain = MicAutoGain.IsChecked == true", codice, StringComparison.Ordinal);
        Assert.Contains("SelectedTag(MicNoiseSuppression)", codice, StringComparison.Ordinal);
    }

    // -----------------------------------------------------------------------
    // Guadagno del microfono
    // -----------------------------------------------------------------------

    [Fact]
    public void IlCursoreDelGuadagnoStaNellaSchedaAudioSottoIlMicrofono()
    {
        var documento = Finestra();
        var scheda = Nominato(documento, "AudioTab");
        var elementi = scheda.Descendants().ToList();

        var microfono = elementi.IndexOf(Nominato(documento, "MicDevice"));
        var cursore = elementi.IndexOf(Nominato(documento, "MicGain"));
        var elaborazione = elementi.IndexOf(Nominato(documento, "MicAutoGain"));

        // Nella scheda Audio vuol dire anche: bloccato con lei dal criterio, che ne
        // disabilita l'intero contenuto. Subito dopo il microfono vuol dire: un Tab dalla
        // scelta del microfono, come i volumi sotto i loro dispositivi.
        Assert.True(microfono >= 0 && cursore > microfono && elaborazione > cursore,
            "Il cursore del guadagno deve stare fra la scelta del microfono e l'elaborazione");
    }

    [Fact]
    public void IlCursoreDelGuadagnoHaEtichettaNomeESpiegazione()
    {
        var documento = Finestra();
        var cursore = Nominato(documento, "MicGain");

        Assert.Contains("decibel", (string?)cursore.Attribute("AutomationProperties.Name") ?? string.Empty, StringComparison.Ordinal);
        Assert.False(string.IsNullOrWhiteSpace((string?)cursore.Attribute("AutomationProperties.HelpText")));

        // L'etichetta collegata e' anche quello che la ricerca per nome (Alt Z) indicizza.
        var etichetta = documento.Descendants(P + "Label")
            .SingleOrDefault(l => ((string?)l.Attribute("Target"))?.Contains("ElementName=MicGain", StringComparison.Ordinal) == true);

        Assert.NotNull(etichetta);
        Assert.Equal("Guadagno del microfono", (string?)etichetta!.Attribute("Content"));
    }

    [Fact]
    public void IlCommentoDelGuadagnoEUnaRegioneDinamica()
        => Assert.Equal("Polite", (string?)Nominato(Finestra(), "MicGainHint").Attribute("AutomationProperties.LiveSetting"));

    [Fact]
    public void ILimitiDelCursoreSonoQuelliDelMotore()
    {
        var stili = XDocument.Load(Percorso(Path.Combine("Temi", "Stili.xaml")));

        var stile = stili.Descendants(P + "Style").Single(s => (string?)s.Attribute(X + "Key") == "GainSlider");

        double Valore(string proprieta) => double.Parse(
            (string)stile.Elements(P + "Setter").Single(s => (string?)s.Attribute("Property") == proprieta).Attribute("Value")!,
            System.Globalization.CultureInfo.InvariantCulture);

        // Un cursore che arriva piu' in la' di quanto il motore accetta si fermerebbe in
        // silenzio al limite, mentre il numero accanto continuerebbe a salire.
        Assert.Equal(MicrophoneProcessing.MinGainDb, Valore("Minimum"));
        Assert.Equal(MicrophoneProcessing.MaxGainDb, Valore("Maximum"));
        Assert.Equal(1, Valore("SmallChange"));
        Assert.Equal(6, Valore("LargeChange"));
        Assert.Equal("GainSlider", ((string?)Nominato(Finestra(), "MicGain").Attribute("Style"))?.Split(' ', '}')[1]);
    }

    [Fact]
    public void CaricamentoESalvataggioToccanoIlGuadagno()
    {
        var codice = File.ReadAllText(Percorso("SettingsWindow.xaml.cs"));

        Assert.Contains("MicGain.Value = settings.MicrophoneProcessing.Gain", codice, StringComparison.Ordinal);
        Assert.Contains("GainDb = (float)Math.Round(MicGain.Value)", codice, StringComparison.Ordinal);
    }

    [Fact]
    public void LaProvaDelGuadagnoSiToglieChiudendoLaFinestra()
    {
        var codice = File.ReadAllText(Percorso("SettingsWindow.xaml.cs"));

        // Alla chiusura, comunque avvenga — Salva, Annulla, Esc, la crocetta — torna sul
        // motore l'elaborazione salvata. Senza, un +18 provato e lasciato con Annulla
        // resterebbe attivo mentre il pannello riaperto mostra il valore di prima.
        Assert.Contains("Closed += (_, _) => RestoreMicGainPreview();", codice, StringComparison.Ordinal);
        Assert.Contains("_audio.SetMicrophoneProcessing(_settingsService.Current.MicrophoneProcessing);", codice, StringComparison.Ordinal);
    }

    // -----------------------------------------------------------------------
    // Commento sotto il cursore
    // -----------------------------------------------------------------------

    [Theory]
    [InlineData(0, "passa com'è")]
    [InlineData(6, "viene alzata")]
    [InlineData(-3, "viene abbassata")]
    public void IlCommentoDiceSeLaVoceVieneAlzataOAbbassata(double guadagno, string atteso)
        => Assert.Contains(atteso, CommentoGuadagnoMicrofono.Testo(guadagno, false, null), StringComparison.Ordinal);

    [Fact]
    public void IlCommentoNonContieneIlNumero()
    {
        // Il numero lo dice gia' lo screen reader sul cursore. Nel commento cambierebbe a
        // ogni pressione della freccia, e l'area dinamica la leggerebbe una seconda volta.
        Assert.Equal(
            CommentoGuadagnoMicrofono.Testo(3, false, null),
            CommentoGuadagnoMicrofono.Testo(12, false, null));
    }

    [Fact]
    public void ConIlControlloAutomaticoIlCommentoAvverteCheIlCursoreContaPoco()
    {
        Assert.Contains("controllo automatico", CommentoGuadagnoMicrofono.Testo(6, true, null), StringComparison.Ordinal);

        // A zero non c'e' niente da avvertire.
        Assert.DoesNotContain("controllo automatico", CommentoGuadagnoMicrofono.Testo(0, true, null), StringComparison.Ordinal);
    }

    [Fact]
    public void UnMicrofonoSilenziatoInWindowsVieneDetto()
    {
        var testo = CommentoGuadagnoMicrofono.Testo(0, false, new CaptureSystemLevel(80, IsMuted: true));

        Assert.Contains("silenziato", testo, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(25, true)]
    [InlineData(49, true)]
    [InlineData(50, false)]
    [InlineData(100, false)]
    public void UnMicrofonoBassoInWindowsVieneDetto(int percento, bool detto)
    {
        var testo = CommentoGuadagnoMicrofono.Testo(0, false, new CaptureSystemLevel(percento, IsMuted: false));

        Assert.Equal(detto, testo.Contains($"al {percento} per cento", StringComparison.Ordinal));
    }

    [Fact]
    public void SenzaLivelloDiWindowsNonSiDiceNiente()
        => Assert.DoesNotContain("Windows", CommentoGuadagnoMicrofono.Testo(6, false, null), StringComparison.Ordinal);
}
