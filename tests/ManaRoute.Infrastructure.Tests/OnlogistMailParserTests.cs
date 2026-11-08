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
    }

}
