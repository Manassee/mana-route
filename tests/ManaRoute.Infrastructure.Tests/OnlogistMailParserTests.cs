using ManaRoute.Application.Abstractions;
using ManaRoute.Domain;
using ManaRoute.Infrastructure.Parsing;
using Shouldly;

namespace ManaRoute.Infrastructure.Tests
{
    public class OnlogistMailParserTests
    {
        private readonly OnlogistMailParser _parser = new();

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


    }

}
