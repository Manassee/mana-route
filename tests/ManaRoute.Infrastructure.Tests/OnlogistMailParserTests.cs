using ManaRoute.Application.Abstractions;
using ManaRoute.Domain;
using ManaRoute.Infrastructure.Parsing;
using Shouldly;

namespace ManaRoute.Infrastructure.Tests
{
    public class OnlogistMailParserTests
    {
        private readonly OnlogistMailParser _parser = new();

        private const string VollstaendigerBody = """
    Von: info@onlogist.com <info@onlogist.com>
    Gesendet: Montag, 14. September 2026 12:43:10
    Betreff: Benachrichtigung: Interessanter Auftrag (ID-# 2565560) von finn GmbH

    Service Informationen ONLOGIST

    Sehr geehrter ONLOGIST-User,

    das System hat einen Treffer basierend auf den individuellen E-Mail-Benachrichtigungseinstellungen gefunden:

    Auftraggeber: "finn GmbH"

    ID-#: "2565560"

    Von: "finn_station_cologne_porz (Josefstraße 12 51143 Köln Germany)"

    Nach: "akb_dortmund (Dammstraße 25 44145 Dortmund Germany)"

    Früheste Abholzeit: "Mi. 16.09.2026 um 10:00 Uhr - 11:00"

    Spätester Lieferzeitpunkt: "Mi. 16.09.2026 um 11:13 Uhr - 17:00"

    Aktueller Preis: 60,11 € EUR

    Diese Nachricht ist KEINE Auftragsbestätigung!
    """;

        private const string GueltigerBetreff =
            "Benachrichtigung: Interessanter Auftrag (ID-# 2565560) von finn GmbH";

        [Fact]
        public void Mail_ohne_passenden_Betreff_ist_keine_Auftragsmail()
        {
            var mail = new EingehendeMail(
                Betreff: "Ihre Rechnung für September",
                TextBody: "Sehr geehrter Kunde, anbei Ihre Rechnung.",
                Empfangen: DateTimeOffset.Now);

            var ergebnis = _parser.Parse(mail);

            ergebnis.ShouldBeOfType<ParseErgebnis.KeineAuftragsmail>();
        }


        [Fact]
        public void BetreffZerlegen_mit_unpassendem_Betreff_liefert_null()
        {
            var daten = OnlogistMailParser.BetreffZerlegen("Ihre Rechnung für September");

            daten.ShouldBeNull();
        }



        [Fact]
        public void BetreffZerlegen_liefert_Id_und_Auftraggeber()
        {
            var betreff = "Benachrichtigung: Interessanter Auftrag (ID-# 2565560) von finn GmbH";

            var daten = OnlogistMailParser.BetreffZerlegen(betreff);

            daten.ShouldNotBeNull();
            daten.OnlogistId.ShouldBe("2565560");
            daten.Auftraggeber.ShouldBe("finn GmbH");
        }

        [Theory]
        [InlineData("mosolf_etzin (Gewerbegebiet Etzin 14669 Etzin Germany)", "14669", "Etzin")]
        [InlineData("finn_station_cologne_porz (Josefstraße 12 51143 Köln Germany)", "51143", "Köln")]
        [InlineData("Michels-Service// Frau Stangenberg (Augsburger Str. 36 86444 Affing-Mühlhausen Deutschland)", "86444", "Affing-Mühlhausen")]
        [InlineData("irgendwas (Hauptstr. 5 60311 Frankfurt am Main Germany)", "60311", "Frankfurt am Main")]
        public void StandortAusklammer_liefert_Plz_und_Ort(string text, string erwartetePlz, string erwarteterOrt)

        {
            
            var ergebnis = OnlogistMailParser.StandortAusklammer(text);

            var erfolg = ergebnis.ShouldBeOfType<StandortErgebnis.Erfolg>();
            erfolg.Standort.Plz.ShouldBe(erwartetePlz);
            erfolg.Standort.Ort.ShouldBe(erwarteterOrt);
        }

        [Theory]
        [InlineData("irgendwas (Hauptstr. 5 Frankfurt am Main Germany)")]
        [InlineData("Josefstraße 12 51143 Köln Germany")]                   
        [InlineData("irgendwas (Hauptstr. 5 5114 Köln Germany)")]
        public void StandortAusklammer_ohne_Plz_liefert_Fehler(string text)
        {
            var ergebnis = OnlogistMailParser.StandortAusklammer(text);
            var fehler = ergebnis.ShouldBeOfType<StandortErgebnis.Fehler>();
            fehler.Nachricht.ShouldContain(text);
            
        }


        [Fact]
        public void AuftragsblockAuschneiden_entfernt_den_Weiterleitungskopf()
        {
            var body = """
                        Von: info@onlogist.com <info@onlogist.com>
                Betreff: Benachrichtigung: Interessanter Auftrag

                Sehr geehrter ONLOGIST-User,

                Von: "finn_station_cologne_porz (Josefstraße 12 51143 Köln Germany)"
                """;
            var block = OnlogistMailParser.AuftragsblockAusschneiden(body);

            block.ShouldNotContain("info@onlogist.com");
            block.ShouldContain("51143");
            
        }

        [Fact]
        public void AuftragsblockAuschneiden_ohne_Weiterleitungskopf_liefert_den_Originaltext()
        {
            var body = """
                Von: "finn_station_cologne_porz (Josefstraße 12 51143 Köln Germany)"
                """;
            var block = OnlogistMailParser.AuftragsblockAusschneiden(body);
            block.ShouldBe(body);
        }

        [Theory]
        [InlineData("Von", "51143", "Köln")]
        [InlineData("Nach", "44145", "Dortmund")]
        public void StandortAusFeld_liefert_den_richtigen_Standort(string feldname, string erwartetePlz, string erwarteterOrt)
        {
            var block = """
                Sehr geehrter ONLOGIST-User,

                Auftraggeber: "finn GmbH"

                Von: "finn_station_cologne_porz (Josefstraße 12 51143 Köln Germany)"

                Nach: "akb_dortmund (Dammstraße 25 44145 Dortmund Germany)"
                """;

            var ergebnis = OnlogistMailParser.StandortAusFeld(block, feldname);

            var erfolg = ergebnis.ShouldBeOfType<StandortErgebnis.Erfolg>();
            erfolg.Standort.Plz.ShouldBe(erwartetePlz);
            erfolg.Standort.Ort.ShouldBe(erwarteterOrt);
        }

        [Theory]
        [InlineData("Absender")]
        [InlineData("Empfänger")]
        public void StandortAusFeld_ohne_passendes_Feld_liefert_Fehler(string feldname)
        {
            var block = """
                Sehr geehrter ONLOGIST-User,

                Auftraggeber: "finn GmbH"

                Von: "finn_station_cologne_porz (Josefstraße 12 51143 Köln Germany)"

                Nach: "akb_dortmund (Dammstraße 25 44145 Dortmund Germany)"
                """;
            var ergebnis = OnlogistMailParser.StandortAusFeld(block, feldname);
            var fehler = ergebnis.ShouldBeOfType<StandortErgebnis.Fehler>();
            fehler.Nachricht.ShouldContain(feldname);
        }


        [Theory]
        [InlineData("Aktueller Preis: 60,11 € EUR", 60.11)]
        [InlineData("Aktueller Preis: 100,00 € EUR", 100.00)]
        public void PreisAusBlock_liefert_den_Betrag(string block, decimal erwartet)
        {
            var preis = OnlogistMailParser.PreisAusBlock(block);
            preis.ShouldBe(erwartet);
        }

        [Fact]
        public void PreisAusBlock_ohne_Preis_liefert_Fehler()
        {
            var block = """
                Sehr ´geehrter ONLOGIST-User,

                Von: "irgendwas (Münchener Straße 5 80331 München Germany)"
                """;
            OnlogistMailParser.PreisAusBlock(block).ShouldBeNull();
        }

        [Theory]
        // Fenster , Ende nur als Uhrzeit
        [InlineData("Früheste Abholzeit: \"Do. 17.09.2026 um 08:00 Uhr - 11:00\"",
            "Früheste Abholzeit", 2026, 9, 17, 8, 0)]
        // ohne Fenster, mit Präfix
        [InlineData("Früheste Abholzeit: \"frühestens Di. 15.09.2026 um 10:00 Uhr\"",
            "Früheste Abholzeit", 2026, 9, 15, 10, 0)]
        // Fenster über zwei Tage - die ERSTE Angabe zählt
        [InlineData("Spätester Lieferzeitpunkt: \"Do. 17.09.2026 um 08:00 Uhr - Fr. 18.09.2026 um 10:00 Uhr\"",
            "Spätester Lieferzeitpunkt", 2026, 9, 17, 8, 0)]
        [InlineData("Spätester Lieferzeitpunkt: \"spätestens Mo. 14.09.2026 um 16:00 Uhr\"",
            "Spätester Lieferzeitpunkt", 2026, 9, 14, 16, 0)]
        public void ZeitpunktAusFeld_liefert_erstes_Datum_mit_Uhrzeit(
            string block, string feldname, int jahr,
            int monat, int tag, int stunde, int minute)
        {
            var zeitpunkt = OnlogistMailParser.ZeitpunktAusFeld(block, feldname);
            zeitpunkt.ShouldBe(new DateTime(jahr, monat, tag, stunde, minute, 0));
        }

        [Fact]
        public void ZeitpunktAusFeld_ohne_passendes_Feld_liefert_null()
        {
            var block = """
        Sehr geehrter ONLOGIST-User,

        Aktueller Preis: 60,11 € EUR
        """;

            OnlogistMailParser.ZeitpunktAusFeld(block, "Früheste Abholzeit").ShouldBeNull();
        }

        [Fact]
        public void ZeitpunktAusFeld_mit_unlesbarem_Datum_liefert_null()
        {
            var block = "Früheste Abholzeit: \"demnächst mal\"";

            OnlogistMailParser.ZeitpunktAusFeld(block, "Früheste Abholzeit").ShouldBeNull();
        }

        [Fact]
        public void Parse_liefert_vollstaendigen_Auftrag()
        {
            var empfangen = new DateTimeOffset(2026, 9, 14, 12, 43, 10, TimeSpan.FromHours(2));
            var mail = new EingehendeMail(GueltigerBetreff, VollstaendigerBody, empfangen);

            var ergebnis = _parser.Parse(mail);

            var auftrag = ergebnis.ShouldBeOfType<ParseErgebnis.Erfolg>().Auftrag;

            auftrag.OnlogistId.ShouldBe("2565560");
            auftrag.Auftraggeber.ShouldBe("finn GmbH");
            auftrag.Abholort.Plz.ShouldBe("51143");
            auftrag.Abholort.Ort.ShouldBe("Köln");
            auftrag.Zielort.Plz.ShouldBe("44145");
            auftrag.Zielort.Ort.ShouldBe("Dortmund");
            auftrag.AbholungAb.ShouldBe(new DateTime(2026, 9, 16, 10, 0, 0));
            auftrag.LieferungBis.ShouldBe(new DateTime(2026, 9, 16, 11, 13, 0));
            auftrag.Preis.ShouldBe(60.11m);
            auftrag.Eingegangen.ShouldBe(empfangen);
        }


        [Fact]
        public void Parse_nimmt_die_Auftragsadresse_nicht_die_der_Weiterleitung()
        {
            var mail = new EingehendeMail(GueltigerBetreff, VollstaendigerBody, DateTimeOffset.Now);

            var auftrag = _parser.Parse(mail).ShouldBeOfType<ParseErgebnis.Erfolg>().Auftrag;

            auftrag.Abholort.Ort.ShouldBe("Köln");
        }


        [Fact]
        public void Parse_ohne_Zielort_meldet_den_Zielort()
        {
            var body = VollstaendigerBody.Replace("Nach:", "Irgendwas:");
            var mail = new EingehendeMail(GueltigerBetreff, body, DateTimeOffset.Now);

            var unlesbar = _parser.Parse(mail).ShouldBeOfType<ParseErgebnis.Unlesbar>();

            unlesbar.Grund.ShouldContain("Nach");
        }

        [Fact]
        public void Parse_mit_unlesbarem_Abholort_meldet_den_Abholort()
        {
            var body = VollstaendigerBody.Replace(
                "Von: \"finn_station_cologne_porz (Josefstraße 12 51143 Köln Germany)\"",
                "Von: \"kaputte Angabe ohne Klammer\"");
            var mail = new EingehendeMail(GueltigerBetreff, body, DateTimeOffset.Now);

            var unlesbar = _parser.Parse(mail).ShouldBeOfType<ParseErgebnis.Unlesbar>();

            unlesbar.Grund.ShouldContain("Von");
        }


        [Fact]
        public void Parse_ohne_Preis_liefert_trotzdem_einen_Auftrag()
        {
            var body = VollstaendigerBody.Replace("Aktueller Preis: 60,11 € EUR", "");
            var mail = new EingehendeMail(GueltigerBetreff, body, DateTimeOffset.Now);

            var auftrag = _parser.Parse(mail).ShouldBeOfType<ParseErgebnis.Erfolg>().Auftrag;

            auftrag.Preis.ShouldBeNull();
            auftrag.Abholort.Ort.ShouldBe("Köln");
        }


    }

}
