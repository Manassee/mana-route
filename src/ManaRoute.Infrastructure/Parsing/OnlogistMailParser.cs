using ManaRoute.Application.Abstractions;
using ManaRoute.Domain;
using System.Globalization;
using System.Text.RegularExpressions;

namespace ManaRoute.Infrastructure.Parsing
{
    public sealed partial class OnlogistMailParser : IAuftragsmailParser
    {
        private const string Begruessung = "Sehr geehrter ONLOGIST-User,";

        private static readonly CultureInfo Deutsch = CultureInfo.GetCultureInfo("de-DE");

        [GeneratedRegex(@"^Benachrichtigung: Interessanter Auftrag \(ID-# (?<id>\d+)\) von (?<auftraggeber>.+)$")]
        private static partial Regex BetreffMuster();

        [GeneratedRegex(@"\(.*?(?<plz>\d{5})\s+(?<ort>.+)\s+\S+\)")]
        private static partial Regex AdressMuster();

        [GeneratedRegex(@"Aktueller Preis:\s*(?<preis>[\d.,]+)")]
        private static partial Regex PreisMuster();

        [GeneratedRegex(@"(?<datum>\d{2}\.\d{2}\.\d{4})\s+um\s+(?<zeit>\d{2}:\d{2})")]
        private static partial Regex ZeitpunktMuster();

        /// <summary>Einstiegspunkt: wandelt eine eingehende Mail in einen Auftrag um.</summary>
        public ParseErgebnis Parse(EingehendeMail mail)
        {
            var betreffdaten = BetreffZerlegen(mail.Betreff);

            if (betreffdaten is null)
                return new ParseErgebnis.KeineAuftragsmail();

            var block = AuftragsblockAusschneiden(mail.TextBody);

            var abholErgebnis = StandortAusFeld(block, "Von");

            if (abholErgebnis is not StandortErgebnis.Erfolg abhol)
                return Unlesbar("Von", abholErgebnis);

            var zielErgebnis = StandortAusFeld(block, "Nach");

            if (zielErgebnis is not StandortErgebnis.Erfolg ziel)
                return Unlesbar("Nach", zielErgebnis);

            var auftrag = new Auftrag(
                betreffdaten.OnlogistId,
                betreffdaten.Auftraggeber,
                abhol.Standort,
                ziel.Standort,
                ZeitpunktAusFeld(block, "Früheste Abholzeit"),
                ZeitpunktAusFeld(block, "Spätester Lieferzeitpunkt"),
                PreisAusBlock(block),
                mail.Empfangen);

            return new ParseErgebnis.Erfolg(auftrag);
        }


        private static ParseErgebnis.Unlesbar Unlesbar(string feldname, StandortErgebnis ergebnis)
        {
            var grund = ergebnis is StandortErgebnis.Fehler fehler
                ? fehler.Nachricht
                : "unbekannter Fehler";

            return new ParseErgebnis.Unlesbar($"Feld '{feldname}': {grund}");
        }

        /// <summary>Holt ID und Auftraggeber aus der Betreffzeile. Null, wenn es keine Auftragsmail ist.</summary>
        internal static Betreffdaten? BetreffZerlegen(string betreff)
        {
            var treffer = BetreffMuster().Match(betreff);

            if (!treffer.Success)
                return null;

            return new Betreffdaten(
                treffer.Groups["id"].Value,
                treffer.Groups["auftraggeber"].Value);
        }

        /// <summary>Schneidet den Weiterleitungskopf ab. Ohne Begrüßung bleibt der Text unverändert.</summary>
        internal static string AuftragsblockAusschneiden(string body)
        {
            var position = body.IndexOf(Begruessung, StringComparison.OrdinalIgnoreCase);

            return position < 0 ? body : body[position..];
        }

        /// <summary>Sucht die Zeile zum Feldnamen (z. B. "Von") und liest deren Adresse aus.</summary>
        internal static StandortErgebnis StandortAusFeld(string block, string feldname)
        {
            var zeile = ZeileZuFeld(block, feldname);

            if (zeile is null)
                return new StandortErgebnis.Fehler($"Feld '{feldname}' nicht gefunden");

            return StandortAusklammer(zeile);
        }

        /// <summary>Liest PLZ und Ort aus der Klammer einer Adresszeile.</summary>
        internal static StandortErgebnis StandortAusklammer(string text)
        {
            var treffer = AdressMuster().Match(text);

            if (!treffer.Success)
                return new StandortErgebnis.Fehler($"Adresse nicht erkannt in: '{Kuerzen(text)}'");

            return Standort.TryErstellen(
                treffer.Groups["plz"].Value,
                treffer.Groups["ort"].Value);
        }

        /// <summary>Liest den Preis aus dem Block. Null, wenn keiner gefunden oder lesbar ist.</summary>
        internal static decimal? PreisAusBlock(string block)
        {
            var treffer = PreisMuster().Match(block);

            if (!treffer.Success)
                return null;

            return decimal.TryParse(treffer.Groups["preis"].Value, NumberStyles.Number, Deutsch, out var preis)
                ? preis
                : null;
        }

        private static string Kuerzen(string text) =>
            text.Length > 80 ? text[..80] : text;


        internal static DateTime? ZeitpunktAusFeld(string block, string feldname)
        {
            var zeile = ZeileZuFeld(block, feldname);

            if (zeile is null)
                return null;

            var treffer = ZeitpunktMuster().Match(zeile);

            if (!treffer.Success)
                return null;

            return DateTime.TryParseExact(
                $"{treffer.Groups["datum"].Value} {treffer.Groups["zeit"].Value}",
                "dd.MM.yyyy HH:mm",
                Deutsch,
                DateTimeStyles.None,
                out var zeitpunkt)
                    ? zeitpunkt
                    : null;
        }

        private static string? ZeileZuFeld(string block, string feldname)
        {
            var praefix = feldname + ":";

            return block
                .Split('\n')
                .FirstOrDefault(z => z.TrimStart().StartsWith(praefix, StringComparison.OrdinalIgnoreCase));
        }
    }
}