using BlindPhone.Core.Domain;
using BlindPhone.Core.Services;
using Xunit;

namespace BlindPhone.Core.Tests;

/// <summary>
/// Verifiche sul passaggio fra le finestre di BlindPhone: i due comandi, le loro
/// combinazioni, l'arrivo sulle postazioni già in servizio, l'ordine in cui le finestre
/// si scorrono e le frasi che lo accompagnano.
/// </summary>
/// <remarks>
/// <para>
/// Il difetto più grave che queste prove impediscono è un ordine che chi ascolta non
/// riesce a prevedere: senza vedere lo schermo, l'unico modo di sapere dove porterà
/// la prossima pressione è aver capito la regola. La regola è quella di ALT+TAB, e le
/// prove la fissano caso per caso.
/// </para>
/// <para>
/// L'altro è una combinazione nuova che ruba un tasto già in uso a chi aggiorna: è
/// il modo più rapido di far perdere fiducia nella configurazione.
/// </para>
/// </remarks>
public sealed class GiroDelleFinestreTests
{
    /// <summary>Una finestra finta: conta solo la sua identità.</summary>
    private sealed class Finestra(string nome)
    {
        public override string ToString() => nome;
    }

    private static readonly Finestra Principale = new("Principale");
    private static readonly Finestra Rubrica = new("Rubrica");
    private static readonly Finestra Guida = new("Guida");

    /// <summary>Le tre finestre aperte nell'ordine principale, rubrica, guida.</summary>
    private static readonly IReadOnlyList<Finestra> Tre = [Principale, Rubrica, Guida];

    /// <summary>
    /// Un giro in cui le finestre sono state usate nell'ordine dato, l'ultima per
    /// ultima: è la situazione dopo che l'operatore ci ha lavorato.
    /// </summary>
    private static GiroDelleFinestre<Finestra> UsateNellOrdine(params Finestra[] finestre)
    {
        var giro = new GiroDelleFinestre<Finestra>();
        foreach (var finestra in finestre) giro.Usata(finestra);
        return giro;
    }

    // -----------------------------------------------------------------------
    // Comandi e combinazioni
    // -----------------------------------------------------------------------

    [Theory]
    [InlineData(HotkeyCommand.NextWindow, "Passa alla finestra successiva di BlindPhone")]
    [InlineData(HotkeyCommand.PreviousWindow, "Passa alla finestra precedente di BlindPhone")]
    public void IDueComandiStannoFraQuelliDiNavigazione(HotkeyCommand comando, string etichetta)
    {
        var voce = HotkeyCommandCatalog.All.Single(c => c.Command == comando);

        Assert.Equal(HotkeyCategory.Navigation, voce.Category);
        Assert.Equal(etichetta, voce.Label);
        Assert.False(string.IsNullOrWhiteSpace(voce.Description));
    }

    [Fact]
    public void InOgniProfiloFornitoIlPassaggioStaSuAltF6SoloInPrimoPiano()
    {
        foreach (var profilo in HotkeyProfile.CreateBuiltIn())
        {
            var avanti = profilo.Get(HotkeyCommand.NextWindow, HotkeyScope.Local);
            var indietro = profilo.Get(HotkeyCommand.PreviousWindow, HotkeyScope.Local);

            Assert.NotNull(avanti);
            Assert.Equal("F6", avanti.Key);
            Assert.Equal(HotkeyModifiers.Alt, avanti.Modifiers);

            Assert.NotNull(indietro);
            Assert.Equal("F6", indietro.Key);
            Assert.Equal(HotkeyModifiers.Alt | HotkeyModifiers.Shift, indietro.Modifiers);

            // Una globale su Alt F6 la toglierebbe a Word e a ogni programma che la usa
            // ancora: da fuori si torna a BlindPhone con la sua combinazione apposta.
            Assert.Null(profilo.Get(HotkeyCommand.NextWindow, HotkeyScope.Global));
            Assert.Null(profilo.Get(HotkeyCommand.PreviousWindow, HotkeyScope.Global));
        }
    }

    [Fact]
    public void InOgniProfiloFornitoAltF6NonEDiNessunAltroComando()
    {
        foreach (var profilo in HotkeyProfile.CreateBuiltIn())
        {
            var altri = profilo.Bindings
                .Where(b => b.Command is not (HotkeyCommand.NextWindow or HotkeyCommand.PreviousWindow))
                .Where(b => b.Key == "F6"
                            && (b.Modifiers & HotkeyModifiers.Alt) == HotkeyModifiers.Alt
                            && (b.Modifiers & (HotkeyModifiers.Control | HotkeyModifiers.Windows)) == HotkeyModifiers.None)
                .ToList();

            Assert.True(altri.Count == 0, $"{profilo.Name}: Alt F6 e' gia' di {string.Join(", ", altri)}");
        }
    }

    [Theory]
    [InlineData(HotkeyCommand.NextWindow)]
    [InlineData(HotkeyCommand.PreviousWindow)]
    public void LeDueCombinazioniNonEntranoInConflittoConNullaDiNoto(HotkeyCommand comando)
    {
        // Lo stesso controllo che fa la scheda Tasti rapidi quando l'operatore assegna
        // una combinazione: tasti riservati da Windows, altri comandi in tutti e due gli
        // ambiti, combinazioni usate di continuo da NVDA e JAWS.
        var profilo = HotkeyProfile.CreateDefault();
        var combinazione = profilo.Get(comando, HotkeyScope.Local)!;
        profilo.Remove(comando, HotkeyScope.Local);

        var esito = new HotkeyConflictDetector().Check(combinazione, profilo, HotkeyCommandCatalog.Labels);

        Assert.True(esito.IsClear, esito.Message);
    }

    // -----------------------------------------------------------------------
    // Postazioni gia' in servizio
    // -----------------------------------------------------------------------

    /// <summary>
    /// Un profilo personale come l'avrebbe salvato la versione precedente: conosce
    /// tutti i comandi tranne i due nuovi, e ha una combinazione cambiata a mano.
    /// </summary>
    private static HotkeyProfile ProfiloDellaVersionePrecedente()
    {
        var profilo = HotkeyProfile.CreateDefault();
        profilo.Name = "Personale";

        foreach (var comando in new[] { HotkeyCommand.NextWindow, HotkeyCommand.PreviousWindow })
        {
            profilo.Remove(comando, HotkeyScope.Local);
            profilo.KnownCommands.Remove(comando);
        }

        profilo.Set(new HotkeyBinding(HotkeyCommand.Answer, "F2", HotkeyModifiers.None, HotkeyScope.Local));
        return profilo;
    }

    [Fact]
    public void UnProfiloSalvatoPrimaRiceveIlPassaggioSenzaPerdereLePersonalizzazioni()
    {
        // Passa dal file, come all'avvio: il profilo letto e' quello che la migrazione
        // trova davvero, con l'elenco dei comandi conosciuti scritto dalla versione
        // precedente.
        var json = HotkeyProfileSerializer.SerializeSingle(ProfiloDellaVersionePrecedente());
        var profilo = HotkeyProfileSerializer.DeserializeSingle(json)!;

        var aggiunti = profilo.AddMissingDefaults();

        Assert.Equal([HotkeyCommand.NextWindow, HotkeyCommand.PreviousWindow], aggiunti.Order());
        Assert.Equal(HotkeyCommand.NextWindow, profilo.Resolve("F6", HotkeyModifiers.Alt, HotkeyScope.Local));
        Assert.Equal(
            HotkeyCommand.PreviousWindow,
            profilo.Resolve("F6", HotkeyModifiers.Alt | HotkeyModifiers.Shift, HotkeyScope.Local));

        // La combinazione cambiata a mano resta com'era.
        Assert.Equal("F2", profilo.Get(HotkeyCommand.Answer, HotkeyScope.Local)?.Key);

        // E la migrazione non si ripete: la volta dopo i due comandi sono conosciuti.
        var riletto = HotkeyProfileSerializer.DeserializeSingle(HotkeyProfileSerializer.SerializeSingle(profilo))!;
        Assert.Empty(riletto.AddMissingDefaults());
    }

    [Fact]
    public void LaMigrazioneNonRubaAltF6AChiLaUsaGia()
    {
        var profilo = ProfiloDellaVersionePrecedente();
        profilo.Set(new HotkeyBinding(HotkeyCommand.AnnounceQueueCount, "F6", HotkeyModifiers.Alt, HotkeyScope.Local));

        profilo.AddMissingDefaults();

        // Il comando nuovo resta senza tasto, e la guida lo dice: e' meglio che
        // cambiare significato a un tasto usato da mesi.
        Assert.Null(profilo.Get(HotkeyCommand.NextWindow, HotkeyScope.Local));
        Assert.Equal(
            HotkeyCommand.AnnounceQueueCount,
            profilo.Resolve("F6", HotkeyModifiers.Alt, HotkeyScope.Local));

        // L'altro verso, che era libero, arriva lo stesso.
        Assert.Equal(
            HotkeyCommand.PreviousWindow,
            profilo.Resolve("F6", HotkeyModifiers.Alt | HotkeyModifiers.Shift, HotkeyScope.Local));
    }

    [Fact]
    public void LaMigrazioneNonRubaAltF6NemmenoAUnaGlobale()
    {
        // Una globale vale anche con BlindPhone in primo piano: la locale nuova sugli
        // stessi tasti non risponderebbe mai.
        var profilo = ProfiloDellaVersionePrecedente();
        profilo.Set(new HotkeyBinding(HotkeyCommand.AnnounceQueueCount, "F6", HotkeyModifiers.Alt, HotkeyScope.Global));

        profilo.AddMissingDefaults();

        Assert.Null(profilo.Get(HotkeyCommand.NextWindow, HotkeyScope.Local));
    }

    // -----------------------------------------------------------------------
    // Premuto e lasciato
    // -----------------------------------------------------------------------

    [Fact]
    public void PremutoELasciatoPortaAllaFinestraUsataPrima()
    {
        var giro = UsateNellOrdine(Guida, Rubrica, Principale);

        var tappa = giro.Scegli(Tre, Principale, VersoDelGiro.Avanti);

        Assert.NotNull(tappa);
        Assert.Same(Rubrica, tappa.Finestra);
        Assert.Equal(2, tappa.Posizione);
        Assert.Equal(3, tappa.Totale);
    }

    [Fact]
    public void PremutoELasciatoDueVolteSiTornaDoveSiEra()
    {
        // E' il gesto piu' frequente: guardare un numero in rubrica e tornare alla
        // principale. Con un ordine che riparte ogni volta dalla stessa finestra, la
        // seconda pressione porterebbe alla guida.
        var giro = UsateNellOrdine(Guida, Rubrica, Principale);

        var andata = giro.Scegli(Tre, Principale, VersoDelGiro.Avanti)!;
        giro.Chiudi();
        var ritorno = giro.Scegli(Tre, andata.Finestra, VersoDelGiro.Avanti)!;
        giro.Chiudi();

        Assert.Same(Rubrica, andata.Finestra);
        Assert.Same(Principale, ritorno.Finestra);
    }

    [Fact]
    public void IndietroPremutoELasciatoPortaAllaFinestraUsataMenoDiRecente()
    {
        var giro = UsateNellOrdine(Guida, Rubrica, Principale);

        var tappa = giro.Scegli(Tre, Principale, VersoDelGiro.Indietro)!;

        Assert.Same(Guida, tappa.Finestra);
        Assert.Equal(3, tappa.Posizione);
    }

    // -----------------------------------------------------------------------
    // Con il modificatore tenuto giu'
    // -----------------------------------------------------------------------

    [Fact]
    public void TenendoGiuIlModificatoreSiScorronoTutteEPoiSiRicomincia()
    {
        var giro = UsateNellOrdine(Guida, Rubrica, Principale);

        var prima = giro.Scegli(Tre, Principale, VersoDelGiro.Avanti)!;
        giro.Usata(prima.Finestra);
        var seconda = giro.Scegli(Tre, prima.Finestra, VersoDelGiro.Avanti)!;
        giro.Usata(seconda.Finestra);
        var terza = giro.Scegli(Tre, seconda.Finestra, VersoDelGiro.Avanti)!;

        Assert.Equal([Rubrica, Guida, Principale], new[] { prima.Finestra, seconda.Finestra, terza.Finestra });
        Assert.Equal([2, 3, 1], new[] { prima.Posizione, seconda.Posizione, terza.Posizione });
    }

    [Fact]
    public void ConMaiuscSiTornaIndietroDiUnaNelloStessoGiro()
    {
        var giro = UsateNellOrdine(Guida, Rubrica, Principale);

        var avanti = giro.Scegli(Tre, Principale, VersoDelGiro.Avanti)!;
        var oltre = giro.Scegli(Tre, avanti.Finestra, VersoDelGiro.Avanti)!;
        var indietro = giro.Scegli(Tre, oltre.Finestra, VersoDelGiro.Indietro)!;

        Assert.Same(Guida, oltre.Finestra);
        Assert.Same(Rubrica, indietro.Finestra);
        Assert.Equal(2, indietro.Posizione);
    }

    [Fact]
    public void LeFinestreAttraversateNonContanoComeUsate()
    {
        // Dalla principale, tenendo giu' il modificatore, si passa per la rubrica e ci
        // si ferma sulla guida. La finestra di prima, adesso, e' la principale da cui si
        // era partiti, non la rubrica attraversata.
        var giro = UsateNellOrdine(Guida, Rubrica, Principale);

        var passaggio = giro.Scegli(Tre, Principale, VersoDelGiro.Avanti)!;
        giro.Usata(passaggio.Finestra);
        var arrivo = giro.Scegli(Tre, passaggio.Finestra, VersoDelGiro.Avanti)!;
        giro.Usata(arrivo.Finestra);
        giro.Chiudi();

        Assert.Equal([Guida, Principale, Rubrica], giro.UsoRecente);
        Assert.Same(Principale, giro.Scegli(Tre, Guida, VersoDelGiro.Avanti)!.Finestra);
    }

    [Fact]
    public void SeLOperatoreVaInUnAltraFinestraIlGiroFinisce()
    {
        var giro = UsateNellOrdine(Guida, Rubrica, Principale);

        giro.Scegli(Tre, Principale, VersoDelGiro.Avanti);
        Assert.True(giro.InCorso);

        // Il fuoco arriva alla guida, non alla rubrica dove il giro l'aveva portato:
        // per esempio con un clic, o con ALT+TAB.
        giro.Usata(Guida);

        Assert.False(giro.InCorso);
        Assert.Same(Guida, giro.UsoRecente[0]);
        Assert.Same(Rubrica, giro.UsoRecente[1]);
    }

    [Fact]
    public void SeSiApreOSiChiudeUnaFinestraIlGiroRicominciaDaCapo()
    {
        var giro = UsateNellOrdine(Rubrica, Principale);
        IReadOnlyList<Finestra> due = [Principale, Rubrica];

        var prima = giro.Scegli(due, Principale, VersoDelGiro.Avanti)!;
        Assert.Same(Rubrica, prima.Finestra);

        // Dalla rubrica si apre la guida: l'elenco fermo all'inizio del giro non la
        // conosce, quindi si riparte dall'ordine d'uso di adesso.
        var dopo = giro.Scegli(Tre, Rubrica, VersoDelGiro.Avanti)!;

        Assert.Same(Principale, dopo.Finestra);
        Assert.Equal(3, dopo.Totale);
    }

    [Fact]
    public void UnGiroAnnullatoNonContaLaFinestraSceltaComeUsata()
    {
        // E' il caso della finestra che Windows non ha lasciato venire davanti:
        // l'operatore non ci e' mai arrivato.
        var giro = UsateNellOrdine(Guida, Rubrica, Principale);

        giro.Scegli(Tre, Principale, VersoDelGiro.Avanti);
        giro.Annulla();
        Assert.Same(Principale, giro.UsoRecente[0]);
        Assert.Same(Rubrica, giro.Scegli(Tre, Principale, VersoDelGiro.Avanti)!.Finestra);
    }

    // -----------------------------------------------------------------------
    // Casi al bordo
    // -----------------------------------------------------------------------

    [Fact]
    public void UnaFinestraMaiUsataVaInFondoNellOrdineDiApertura()
    {
        // La guida e' aperta ma non ha mai avuto il fuoco: esiste, e va raggiunta.
        var giro = UsateNellOrdine(Rubrica, Principale);

        Assert.Equal([Principale, Rubrica, Guida], giro.Ordina(Tre, Principale));
    }

    [Fact]
    public void ConUnaSolaFinestraNonSiVaDaNessunaParte()
    {
        var giro = UsateNellOrdine(Principale);

        Assert.Null(giro.Scegli([Principale], Principale, VersoDelGiro.Avanti));
        Assert.Null(giro.Scegli([Principale], Principale, VersoDelGiro.Indietro));
        Assert.Null(giro.Scegli([], null, VersoDelGiro.Avanti));
        Assert.False(giro.InCorso);
    }

    [Fact]
    public void DaFuoriAvantiPortaAllUltimaUsataEIndietroAllaMenoRecente()
    {
        // E' il caso di una combinazione globale premuta da un altro programma: nessuna
        // finestra di BlindPhone e' quella corrente.
        var giro = UsateNellOrdine(Guida, Rubrica, Principale);

        var avanti = giro.Scegli(Tre, null, VersoDelGiro.Avanti)!;
        giro.Annulla();
        var indietro = giro.Scegli(Tre, null, VersoDelGiro.Indietro)!;

        Assert.Same(Principale, avanti.Finestra);
        Assert.Equal(1, avanti.Posizione);
        Assert.Same(Guida, indietro.Finestra);
        Assert.Equal(3, indietro.Posizione);
    }

    [Fact]
    public void DaFuoriAncheUnaSolaFinestraSiRaggiunge()
    {
        var giro = UsateNellOrdine(Principale);

        var tappa = giro.Scegli([Principale], null, VersoDelGiro.Avanti)!;

        Assert.Same(Principale, tappa.Finestra);
        Assert.Equal(1, tappa.Totale);
    }

    [Fact]
    public void LeFinestreChiuseSiDimenticano()
    {
        var giro = UsateNellOrdine(Guida, Rubrica, Principale);

        giro.Conserva([Principale, Rubrica]);

        Assert.Equal([Principale, Rubrica], giro.UsoRecente);
    }

    [Fact]
    public void IlFuocoCheArrivaAllaFinestraSceltaNonChiudeIlGiro()
    {
        // Portare davanti la finestra le da' il fuoco: e' l'effetto del giro, non un
        // cambio di finestra deciso dall'operatore.
        var giro = UsateNellOrdine(Guida, Rubrica, Principale);

        var tappa = giro.Scegli(Tre, Principale, VersoDelGiro.Avanti)!;
        giro.Usata(tappa.Finestra);

        Assert.True(giro.InCorso);
        Assert.Same(Principale, giro.UsoRecente[0]);
    }

    // -----------------------------------------------------------------------
    // Le frasi
    // -----------------------------------------------------------------------

    [Fact]
    public void ConLoScreenReaderSiDiceSoloIlPostoNelGiro()
    {
        // Il titolo lo legge gia' lo screen reader quando la finestra viene davanti.
        Assert.Equal("Finestra 2 di 3", AnnunciDelGiro.Arrivo("Rubrica", 2, 3, titoloGiaLetto: true));
    }

    [Fact]
    public void SenzaScreenReaderSiDiceAncheIlTitolo()
    {
        Assert.Equal("Rubrica, finestra 2 di 3", AnnunciDelGiro.Arrivo("Rubrica", 2, 3, titoloGiaLetto: false));
        Assert.Equal("senza titolo, finestra 1 di 2", AnnunciDelGiro.Arrivo("  ", 1, 2, titoloGiaLetto: false));
    }

    [Fact]
    public void ConUnaModaleApertaSiDiceQualeEComeSbloccarsi()
    {
        Assert.Equal(
            "E' aperta la finestra Impostazioni: chiudila per passare alle altre",
            AnnunciDelGiro.ModaleAperta("Impostazioni"));

        Assert.Contains("chiudila per passare alle altre", AnnunciDelGiro.ModaleAperta(null));
    }

    [Fact]
    public void LeFrasiNonHannoLettereAccentate()
    {
        string[] frasi =
        [
            AnnunciDelGiro.Arrivo("Rubrica", 2, 3, titoloGiaLetto: true),
            AnnunciDelGiro.Arrivo("Rubrica", 2, 3, titoloGiaLetto: false),
            AnnunciDelGiro.ModaleAperta("Impostazioni"),
            AnnunciDelGiro.ModaleAperta(null),
            AnnunciDelGiro.NonRiuscito("Rubrica"),
            AnnunciDelGiro.NessunAltra,
            AnnunciDelGiro.NessunaAperta,
        ];

        Assert.All(frasi, frase => Assert.DoesNotContain(frase, c => c > 127));
        Assert.Equal("Nessun'altra finestra di BlindPhone aperta", AnnunciDelGiro.NessunAltra);
    }
}
