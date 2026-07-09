using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using WViewer.Logic.Interfaces;

namespace WViewer.Logic.Services
{
    public class UrlValidator : IUrlValidator
    {
        // UnterstÃ¼tzte Protokolle (allgemein)
        private static readonly string[] SupportedSchemes =
        {
            "http",
            "https",
            "ftp",
            "ftps",
            "mailto",
            "file",
            "data"
        };
        // Bekannte Domain-Erweiterungen fÃ¼r automatische Erkennung
        private static readonly string[] CommonTlds =
        {
            ".com", ".org", ".net", ".de", ".uk", ".fr", ".it", ".es", ".nl",
            ".edu", ".gov", ".mil", ".io", ".co", ".tv", ".live", ".stream",
            ".info", ".biz", ".mobi", ".name", ".pro", ".museum", ".aero", ".to"
        };
        // Versucht eine URL zu reparieren/zu vervollstÃ¤ndigen
        public string TryRepairUrl(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return input;

            string trimmed = input.Trim();

            // 1. Entferne unerwÃ¼nschte Zeichen am Anfang/Ende
            trimmed = trimmed.Trim('\'', '"', '<', '>', ' ', '\t', '\n', '\r');

            // 2. Wenn es bereits eine gÃ¼ltige URL ist, zurÃ¼ckgeben
            if (IsValidUrl(trimmed))
                return trimmed;

            // 3. PrÃ¼fe ob es eine E-Mail-Adresse ist
            if (IsValidEmail(trimmed))
                return $"mailto:{trimmed}";

            // 4. PrÃ¼fe ob ein Protokoll fehlt
            if (!HasProtocol(trimmed))
            {
                // 4a. PrÃ¼fe ob es wie eine Domain aussieht
                if (LooksLikeDomain(trimmed))
                {
                    // FÃ¼ge https:// voran (Standard fÃ¼r Web)
                    return $"https://{trimmed}";
                }

                // 4b. PrÃ¼fe ob es eine IP-Adresse ist
                if (LooksLikeIpAddress(trimmed))
                {
                    return $"http://{trimmed}";
                }

                // 4c. PrÃ¼fe ob es ein lokaler Pfad ist
                if (LooksLikeLocalPath(trimmed))
                {
                    return $"file:///{trimmed.Replace("\\", "/")}";
                }
            }

            // 5. PrÃ¼fe ob Protokoll korrigiert werden muss
            if (HasMalformedProtocol(trimmed))
            {
                // Korrigiere hÃ¤ufige Tippfehler
                trimmed = CorrectProtocolTypos(trimmed);
            }

            // 6. FÃ¼ge fehlendes www. hinzu wenn nÃ¶tig
            if (ShouldAddWww(trimmed))
            {
                trimmed = AddWwwPrefix(trimmed);
            }

            return trimmed;
        }
        // Validiert ob eine URL gÃ¼ltig ist
        public bool IsValidUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
                return false;

            string trimmed = url.Trim();

            try
            {
                if (!Uri.TryCreate(trimmed, UriKind.Absolute, out Uri uri))
                    return false;

                return SupportedSchemes.Any(
                    scheme => uri.Scheme.Equals(scheme, StringComparison.OrdinalIgnoreCase));
            }
            catch
            {
                return false;
            }
        }

        // Validiert und repariert URL wenn nÃ¶tig
        public (bool IsValid, string RepairedUrl, string ErrorMessage) ValidateAndRepairUrl(string url, bool allowEmpty = false)
        {
            // Leere URLs sind optional erlaubt
            if (string.IsNullOrWhiteSpace(url))
            {
                if (allowEmpty)
                    return (true, url, null);  // Erlaubt - KEINE Fehlermeldung!
                else
                    return (false, url, "URL cannot be empty.");  // Nur hier Fehlermeldung
            }

            string trimmed = url.Trim();

            // 1. Direkte Validierung
            if (IsValidUrl(trimmed))
                return (true, trimmed, null);

            // 2. Versuche zu reparieren
            string repairedUrl = TryRepairUrl(trimmed);

            // 3. Validiere die reparierte URL
            if (IsValidUrl(repairedUrl))
            {
                // Erfolgreich repariert - keine Meldung nÃ¶tig
                return (true, repairedUrl, null);
            }

            // 4. URL ist ungÃ¼ltig und konnte nicht repariert werden
            string error = BuildErrorMessage(trimmed);
            return (false, url, error);
        }

        // Erstellt eine hilfreiche Fehlermeldung
        private static string BuildErrorMessage(string url)
        {
            // Diese Methode wird NUR fÃ¼r nicht-leere, ungÃ¼ltige URLs aufgerufen
            if (url.Contains(" "))
                return "URLs should not contain spaces. Please remove spaces or encode them with %20.";

            if (url.Contains("@") && !url.Contains("mailto:"))
                return "This looks like an email address. Use 'mailto:email@example.com' format.";

            if (url.Contains("\\") && !url.StartsWith("file://"))
                return "This looks like a Windows file path. Use 'file:///C:/path/to/file' format.";

            return $"The entered text is not a valid URL.\n\nEntered: {url}\n\n" +
                   "Valid URL examples:\n" +
                   "- https://example.com\n" +
                   "- http://192.168.1.1\n" +
                   "- mailto:user@example.com\n" +
                   "- file:///C:/Users/Name/file.txt";
        }

        // Hilfsmethoden
        private static bool HasProtocol(string url)
        {
            return url.Contains("://") || url.StartsWith("mailto:");
        }

        private static bool LooksLikeDomain(string text)
        {
            // Muss einen Punkt haben (Domain.TLD)
            if (!text.Contains('.'))
                return false;

            // Sollte keine Leerzeichen enthalten
            if (text.Contains(' '))
                return false;

            // Extrahiere den Domain-Teil (alles vor erstem / oder ?)
            string domainPart = text.Split('/', '?')[0];

            // PrÃ¼fe ob der letzte Teil nach dem Punkt eine typische TLD-LÃ¤nge hat
            string[] parts = domainPart.Split('.');
            if (parts.Length >= 2)
            {
                string lastPart = parts.Last().ToLower();

                // TLDs sind meist 2-6 Zeichen lang
                if (lastPart.Length >= 2 && lastPart.Length <= 6)
                {
                    // PrÃ¼fe ob es nur Buchstaben sind (keine Zahlen oder Sonderzeichen)
                    if (lastPart.All(c => char.IsLetter(c)))
                    {
                        return true;
                    }
                }
            }

            // PrÃ¼fe auf bekannte TLDs (auch im gesamten Text)
            foreach (string tld in CommonTlds)
            {
                if (text.ToLowerInvariant().Contains(tld.ToLowerInvariant()))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool LooksLikeIpAddress(string text)
        {
            // Einfache IPv4-Erkennung
            string pattern = @"^\d{1,3}(\.\d{1,3}){3}(:\d+)?$";
            return Regex.IsMatch(text, pattern);
        }

        private static bool LooksLikeLocalPath(string text)
        {
            // Windows-Pfad (C:\ oder \\Server\)
            if (text.Contains(":\\") || text.StartsWith("\\\\"))
                return true;

            // Unix-Pfad mit / und kein :// (also kein Protokoll)
            if (text.StartsWith("/") && !text.Contains("://"))
                return true;

            return false;
        }

        private static bool HasMalformedProtocol(string url)
        {
            // HÃ¤ufige Tippfehler bei Protokollen
            string[] malformedProtocols =
            {
                "htttp://", "htps://", "http//", "https//",
                "ttp://", "tps://", "htp://", "http:"
            };

            foreach (string malformed in malformedProtocols)
            {
                if (url.StartsWith(malformed, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        private static string CorrectProtocolTypos(string url)
        {
            string lowerUrl = url.ToLower();

            if (lowerUrl.StartsWith("htttp://"))
                return "http://" + url.Substring("htttp://".Length);

            if (lowerUrl.StartsWith("htps://"))
                return "https://" + url.Substring("htps://".Length);

            if (lowerUrl.StartsWith("http//"))
                return "http://" + url.Substring("http//".Length);

            if (lowerUrl.StartsWith("https//"))
                return "https://" + url.Substring("https//".Length);

            if (lowerUrl.StartsWith("ttp://"))
                return "http://" + url.Substring("ttp://".Length);

            if (lowerUrl.StartsWith("tps://"))
                return "https://" + url.Substring("tps://".Length);

            if (lowerUrl.StartsWith("htp://"))
                return "http://" + url.Substring("htp://".Length);

            if (lowerUrl.StartsWith("http:"))
                return "http://" + url.Substring("http:".Length);

            return url;
        }

        private static bool ShouldAddWww(string url)
        {
            if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                return false;

            // Extrahiere den Teil nach dem Protokoll
            string withoutProtocol = url.Contains("://")
                ? url.Substring(url.IndexOf("://") + 3)
                : url;

            // Wenn keine Subdomain vorhanden ist und es eine Domain ist
            return !withoutProtocol.StartsWith("www.", StringComparison.OrdinalIgnoreCase) &&
                   !withoutProtocol.Contains("/") &&
                   withoutProtocol.Contains('.') &&
                   !withoutProtocol.Any(c => char.IsDigit(c)) &&
                   !withoutProtocol.Contains("localhost");
        }

        private static string AddWwwPrefix(string url)
        {
            int protocolEnd = url.IndexOf("://") + 3;
            return url.Insert(protocolEnd, "www.");
        }

        private static bool IsValidEmail(string text)
        {
            try
            {
                string pattern = @"^[^@\s]+@[^@\s]+\.[^@\s]+$";
                return Regex.IsMatch(text, pattern);
            }
            catch
            {
                return false;
            }
        }
    }
}
