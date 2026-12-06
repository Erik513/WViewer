using System;

namespace WViewer.Logic.Services
{
    internal static class WebsiteAddress
    {
        internal static bool TryParse(string input, out Uri uri)
        {
            string text = input?.Trim() ?? string.Empty;
            if (!text.Contains("://"))
                text = "https://" + text;

            return Uri.TryCreate(text, UriKind.Absolute, out uri) && IsWebUri(uri);
        }

        internal static bool IsWebUri(Uri uri)
        {
            return uri != null && uri.IsAbsoluteUri
                && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
                && !string.IsNullOrWhiteSpace(uri.Host);
        }
    }
}
