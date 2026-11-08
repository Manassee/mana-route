
using ManaRoute.Application.Abstractions;
using ManaRoute.Domain;
using System.Text.RegularExpressions;
namespace ManaRoute.Infrastructure.Parsing
{
    public sealed partial class OnlogistMailParser : IAuftragsmailParser
    {
        [GeneratedRegex(@"^Benachrichtigung: Interessanter Auftrag \(ID-# (?<id>\d+)\) von (?<auftraggeber>.+)$")]
        private static partial Regex BetreffMuster();

        [GeneratedRegex(@"\(.*?(?<plz>\d{5})\s+(?<ort>.+)\s+\S+\)")]
        private static partial Regex AdressMuster();


        // Methode 1: zerlegt nur den Betreff
        internal static Betreffdaten? BetreffZerlegen(string betreff)
        {
            var treffer = BetreffMuster().Match(betreff);

            if (!treffer.Success)
                return null;

            return new Betreffdaten(
                treffer.Groups["id"].Value,
                treffer.Groups["auftraggeber"].Value);
        }

        // Methode 2: der eigentliche Einstiegspunkt
        public ParseErgebnis Parse(EingehendeMail mail)
        {
            var betreffdaten = BetreffZerlegen(mail.Betreff);

            if (betreffdaten is null)
                return new ParseErgebnis.KeineAuftragsmail();

            throw new NotImplementedException("Body-Parsing folgt");
        }

        internal static StandortErgebnis StandortAusklammer(string plz)
        {
            var treffer = AdressMuster().Match(plz);
            if (!treffer.Success)
                return new StandortErgebnis.Fehler($"PLZ hat unerwartetes Format: '{plz}'");

            return Standort.TryErstellen(
                treffer.Groups["plz"].Value,
                treffer.Groups["ort"].Value);
        }


        internal static string AuftragsblockAusschneiden(string body)
        {
            
            var position = body.IndexOf("Sehr geehrter ONLOGIST-User,", StringComparison.OrdinalIgnoreCase);
            
            if (position < 0)
                return body;
            

            return body[position..];
        }

        internal static StandortErgebnis StandortAusFeld(string block, string feldname)
        {
            var zeilen = block.Split('\n');
            var zeile = zeilen.FirstOrDefault(z => z.TrimStart().StartsWith(feldname + ":", StringComparison.OrdinalIgnoreCase));
            if(zeile is null)
                return new StandortErgebnis.Fehler($"Feld '{feldname}' nicht gefunden");

            return StandortAusklammer(zeile);
        }


    }
}
