using System.Security;

namespace QuickInfo
{
    /// <summary>
    /// The OpenSearch description of the site. With it a browser offers to add the site as a
    /// search engine, and a query that is typed in the address bar is opened as /?q=query.
    /// See https://developer.mozilla.org/en-US/docs/Web/XML/Guides/OpenSearch.
    /// </summary>
    public static class OpenSearch
    {
        public const string ContentType = "application/opensearchdescription+xml";

        public const string Path = "/opensearch.xml";

        /// <param name="scheme">"http" or "https"</param>
        /// <param name="host">The host of the site, with the port if it is not the default port.</param>
        public static string GetDescription(string scheme, string host)
        {
            var site = SecurityElement.Escape(scheme + "://" + host);

            // A browser writes a space of the query as "+", which is why the query has the name "q":
            // the page reads "+" as a space only in the value of "q" (see getQueryFromUrl in scripts.js).
            return $@"<?xml version=""1.0"" encoding=""UTF-8""?>
<OpenSearchDescription xmlns=""http://a9.com/-/spec/opensearch/1.1/"">
  <ShortName>Quick Info</ShortName>
  <Description>Instant answers: unit and color conversions, math, Unicode, dates and more</Description>
  <InputEncoding>UTF-8</InputEncoding>
  <Image width=""16"" height=""16"" type=""image/x-icon"">{site}/favicon.ico</Image>
  <Url type=""text/html"" method=""get"" template=""{site}/?q={{searchTerms}}""/>
</OpenSearchDescription>
";
        }
    }
}
