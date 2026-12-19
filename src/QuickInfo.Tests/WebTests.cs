using System;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace QuickInfo.Tests
{
    public class WebTests
    {
        private static async Task<string> GetResponse(string query, string forwardedFor = null)
        {
            await using var application = new WebApplicationFactory<Program>();
            using var client = application.CreateClient();

            using var request = new HttpRequestMessage(HttpMethod.Get, "api/Answers?query=" + Uri.EscapeDataString(query));
            if (forwardedFor != null)
            {
                request.Headers.Add("X-Forwarded-For", forwardedFor);
            }

            using var response = await client.SendAsync(request);
            return await response.Content.ReadAsStringAsync();
        }

        [Theory]
        [InlineData("/")]
        [InlineData("/scripts.js")]
        [InlineData("/styles.css")]
        public async Task BrowserIsToldToAskForChangedStaticFiles(string path)
        {
            await using var application = new WebApplicationFactory<Program>();
            using var client = application.CreateClient();

            using var response = await client.GetAsync(path);
            Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
            Assert.True(response.Headers.CacheControl?.NoCache);
            Assert.NotNull(response.Headers.ETag);
        }

        private static async Task<(string content, string contentType)> Get(string path, string accept = null)
        {
            await using var application = new WebApplicationFactory<Program>();
            using var client = application.CreateClient();

            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            if (accept != null)
            {
                request.Headers.Add("Accept", accept);
            }

            using var response = await client.SendAsync(request);
            Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
            return (await response.Content.ReadAsStringAsync(), response.Content.Headers.ContentType?.ToString());
        }

        [Fact]
        public async Task HelpIsRenderedForEveryProcessor()
        {
            var (content, _) = await Get("api/Answers?query=%3F");
            Assert.DoesNotContain("class=\"exception\"", content);
            Assert.Contains("15% of 80", content);
            Assert.Contains("nato quick", content);
            Assert.Contains("#fff on #777", content);
            Assert.Contains("192.168.1.0/24", content);
        }

        [Fact]
        public async Task EveryQueryOfDemoHasAnswer()
        {
            await using var application = new WebApplicationFactory<Program>();
            using var client = application.CreateClient();

            // the list of the queries in the script is a list of JSON strings
            var script = await client.GetStringAsync("scripts.js");
            int start = script.IndexOf("var terms = [", StringComparison.Ordinal);
            Assert.True(start >= 0);
            start = script.IndexOf('[', start);
            int end = script.IndexOf("];", start, StringComparison.Ordinal);
            using var list = System.Text.Json.JsonDocument.Parse(script.Substring(start, end - start + 1));
            var terms = list.RootElement.EnumerateArray().Select(t => t.GetString()).ToArray();
            Assert.True(terms.Length > 80);
            Assert.Equal(terms.Length, terms.Distinct().Count());

            foreach (var term in terms)
            {
                // the exchange rates are downloaded for this query
                if (term == "150 EUR in USD")
                {
                    continue;
                }

                var json = await client.GetStringAsync("api/answers?format=json&query=" + Uri.EscapeDataString(term));
                using var document = System.Text.Json.JsonDocument.Parse(json);

                // one object for one query, and an array of objects for queries separated by "|"
                var root = document.RootElement;
                var results = root.ValueKind == System.Text.Json.JsonValueKind.Array ? root.EnumerateArray().ToArray() : new[] { root };
                foreach (var result in results)
                {
                    Assert.True(result.GetProperty("answers").GetArrayLength() > 0, "no answer for the demo query " + term);
                }
            }
        }

        [Fact]
        public async Task HelpHasApiHintBelowAnswers()
        {
            var (content, _) = await Get("api/Answers?query=%3F");
            int hint = content.IndexOf("<div class=\"apiHint\">", StringComparison.Ordinal);
            Assert.True(hint > content.LastIndexOf("class=\"answerBlock\"", StringComparison.Ordinal));

            // the notes about the help filter and the list of queries are between the answers and the API hint
            int note = content.IndexOf("<div class=\"helpNote\">Press Enter or click in the empty box for the list of your last queries.", StringComparison.Ordinal);
            Assert.InRange(note, content.LastIndexOf("class=\"answerBlock\"", StringComparison.Ordinal), hint);
            Assert.Contains("<div class=\"helpNote\">Enter <a href=\"?%3F%20color\"", content);
            Assert.Contains("<a href=\"api/answers?query=guid&amp;format=text\" target=\"_blank\">api/answers?query=guid&amp;format=text</a>", content.Substring(hint));
            Assert.Contains("<a href=\"api/answers?query=guid&amp;format=json\" target=\"_blank\">&amp;format=json</a>", content.Substring(hint));

            // the two addresses of the hint return an answer
            var (text, _) = await Get("api/answers?query=guid&format=text");
            Assert.True(Guid.TryParseExact(text.Split(new[] { Environment.NewLine }, StringSplitOptions.None)[0], "D", out _));
            var (json, _) = await Get("api/answers?query=guid&format=json");
            using var document = System.Text.Json.JsonDocument.Parse(json);
            Assert.Equal("RandomGuid", document.RootElement.GetProperty("answers")[0].GetProperty("processor").GetString());

            // only the help has the hint
            (content, _) = await Get("api/Answers?query=255");
            Assert.DoesNotContain("apiHint", content);
        }

        [Fact]
        public async Task AnswerIsHtmlWithoutFormat()
        {
            var (content, _) = await Get("api/Answers?query=255");
            Assert.Contains("<div", content);
            Assert.Contains("255 = 0xFF", content);
        }

        [Theory]
        [InlineData("api/Answers?query=255&format=text", null)]
        [InlineData("api/Answers?query=255&format=TEXT", null)]
        [InlineData("api/Answers?query=255", "text/plain")]
        public async Task AnswerAsText(string path, string accept)
        {
            var (content, contentType) = await Get(path, accept);
            Assert.Equal("text/plain; charset=utf-8", contentType);
            Assert.DoesNotContain("<", content);
            Assert.Contains("Factors: 3 5 17", content);
            Assert.Contains("255 = 0xFF", content);
            Assert.Contains("CCLV", content);
        }

        [Fact]
        public async Task AnswerAsTextIsOnlyTheAnswer()
        {
            var (content, _) = await Get("api/Answers?format=text&query=" + Uri.EscapeDataString("3 tsp in tbsp"));
            Assert.Equal("3 tsp = 1 tbsp", content);

            (content, _) = await Get("api/Answers?format=text&query=guid");
            var lines = content.Split(new[] { Environment.NewLine }, StringSplitOptions.None);
            Assert.Equal(2, lines.Length);
            Assert.True(Guid.TryParseExact(lines[0], "D", out var guid));
            Assert.Equal(guid.ToString("D").ToUpperInvariant(), lines[1]);

            (content, _) = await Get("api/Answers?format=text&query=zzzzqqqqxxxx");
            Assert.Equal("", content);

            (content, _) = await Get("api/Answers?format=text");
            Assert.Equal("", content);
        }

        [Theory]
        [InlineData("api/Answers?query=255&format=json", null)]
        [InlineData("api/Answers?query=255", "application/json")]
        public async Task AnswerAsJson(string path, string accept)
        {
            var (content, contentType) = await Get(path, accept);
            Assert.Equal("application/json; charset=utf-8", contentType);

            using var json = System.Text.Json.JsonDocument.Parse(content);
            var root = json.RootElement;
            Assert.Equal("255", root.GetProperty("query").GetString());

            var answers = root.GetProperty("answers").EnumerateArray().ToArray();
            var hex = answers.Single(a => a.GetProperty("processor").GetString() == "Hex");
            Assert.Equal("255 = 0xFF", hex.GetProperty("text").GetString());

            // the name of the class of each processor, and the name that the page displays for it
            Assert.Equal("Hex", hex.GetProperty("name").GetString());
            Assert.Contains(answers, a => a.GetProperty("processor").GetString() == "Win32Error" && a.GetProperty("name").GetString() == "Win32 error");

            // the result of the Hex processor is a list with one paragraph
            var paragraph = hex.GetProperty("result").EnumerateArray().Single();
            Assert.Equal("255 = 0xFF", paragraph.GetProperty("text").GetString());
            Assert.Equal("Paragraph", paragraph.GetProperty("kind").GetString());
            Assert.Equal("Fixed", paragraph.GetProperty("style").GetString());
        }

        [Fact]
        public async Task SeveralQueriesAsTextAndJson()
        {
            var (content, _) = await Get("api/Answers?format=text&query=" + Uri.EscapeDataString("3 tsp in tbsp|1 cup in oz"));
            Assert.Equal(
                "> 3 tsp in tbsp" + Environment.NewLine + "3 tsp = 1 tbsp" + Environment.NewLine + Environment.NewLine +
                "> 1 cup in oz" + Environment.NewLine + "1 cup = 8 fl oz",
                content);

            (content, _) = await Get("api/Answers?format=json&query=" + Uri.EscapeDataString("3 tsp in tbsp|zzzzqqqqxxxx"));
            using var json = System.Text.Json.JsonDocument.Parse(content);
            var queries = json.RootElement.EnumerateArray().ToArray();
            Assert.Equal(2, queries.Length);
            Assert.Equal("3 tsp in tbsp", queries[0].GetProperty("query").GetString());
            Assert.Equal("3 tsp = 1 tbsp", queries[0].GetProperty("answers")[0].GetProperty("text").GetString());
            Assert.Equal(0, queries[1].GetProperty("answers").GetArrayLength());
        }

        [Fact]
        public async Task JsonHasTextOfQueryAsItIs()
        {
            var (content, _) = await Get("api/Answers?format=json&query=" + Uri.EscapeDataString("<b>\"é\"</b>"));
            using var json = System.Text.Json.JsonDocument.Parse(content);
            Assert.Equal("<b>\"é\"</b>", json.RootElement.GetProperty("query").GetString());
        }

        [Fact]
        public async Task OpenSearchDescriptionHasAddressOfSite()
        {
            var (content, contentType) = await Get("opensearch.xml");
            Assert.Equal("application/opensearchdescription+xml", contentType);

            var xml = System.Xml.Linq.XDocument.Parse(content);
            System.Xml.Linq.XNamespace ns = "http://a9.com/-/spec/opensearch/1.1/";
            Assert.Equal("Quick Info", xml.Root.Element(ns + "ShortName").Value);
            Assert.Equal("http://localhost/?q={searchTerms}", xml.Root.Element(ns + "Url").Attribute("template").Value);
            Assert.Equal("http://localhost/favicon.ico", xml.Root.Element(ns + "Image").Value);

            var (page, _) = await Get("/");
            Assert.Contains("<link rel=\"search\" type=\"application/opensearchdescription+xml\" title=\"Quick Info\" href=\"opensearch.xml\">", page);
        }

        [Fact]
        public void OpenSearchDescriptionIsXmlForAnyHost()
        {
            var xml = System.Xml.Linq.XDocument.Parse(OpenSearch.GetDescription("https", "a<b>&\"c\""));
            System.Xml.Linq.XNamespace ns = "http://a9.com/-/spec/opensearch/1.1/";
            Assert.Equal("https://a<b>&\"c\"/?q={searchTerms}", xml.Root.Element(ns + "Url").Attribute("template").Value);
        }

        [Theory]
        [InlineData("favicon.ico", "image/x-icon")]
        [InlineData("favicon.svg", "image/svg+xml")]
        public async Task PageHasIcon(string path, string expectedContentType)
        {
            await using var application = new WebApplicationFactory<Program>();
            using var client = application.CreateClient();

            using var response = await client.GetAsync(path);
            Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(expectedContentType, response.Content.Headers.ContentType?.MediaType);

            var bytes = await response.Content.ReadAsByteArrayAsync();
            if (path.EndsWith(".ico"))
            {
                // an icon file with three pictures: 16, 32 and 48 pixels
                Assert.Equal(new byte[] { 0, 0, 1, 0, 3, 0 }, bytes.Take(6));
                Assert.Equal(new byte[] { 16, 32, 48 }, new[] { bytes[6], bytes[6 + 16], bytes[6 + 32] });
            }
            else
            {
                System.Xml.Linq.XDocument.Parse(System.Text.Encoding.UTF8.GetString(bytes));
            }

            var page = await client.GetStringAsync("/");
            Assert.Contains("href=\"" + path + "\"", page);
        }

        [Fact]
        public void PreformattedTextAndColorSampleAreRendered()
        {
            var html = HtmlRenderer.RenderObject(NodeFactory.Preformatted("{\n  \"a\": 1\n}"));
            Assert.Contains("<div class=\"fixed preformatted\">{<br/>  &quot;a&quot;: 1<br/>}</div>", html);

            // a line break of Windows is one line break
            html = HtmlRenderer.RenderObject(NodeFactory.Preformatted("{\r\n  \"a\": 1\r\n}"));
            Assert.Contains("<div class=\"fixed preformatted\">{<br/>  &quot;a&quot;: 1<br/>}</div>", html);

            html = HtmlRenderer.RenderObject(NodeFactory.ColorSample("text", "#FFFFFF", "#777777"));
            Assert.Contains("<div class=\"colorSample\" style=\"color:#FFFFFF;background:#777777\">text</div>", html);
        }

        [Theory]
        // The query is displayed as the header of each answer of a multiple query.
        [InlineData("<img src=x onerror=alert(1)>|x")]
        // The URL decoder displays the decoded text.
        [InlineData("%3Cimg src=x onerror=alert(1)%3E")]
        // An exception page displays the exception text.
        [InlineData("<img src=x onerror=alert(1)>")]
        public async Task UserTextIsHtmlEncoded(string query)
        {
            var response = await GetResponse(query);
            Assert.DoesNotContain("<img", response);
        }

        [Fact]
        public async Task DecodedUrlIsDisplayedAsText()
        {
            var response = await GetResponse("%3Cb%3E%26");
            Assert.Contains("URL decoded: &lt;b&gt;&amp;", response);
        }

        [Fact]
        public void TextOfNodeIsHtmlEncoded()
        {
            var html = HtmlRenderer.RenderObject(NodeFactory.Answer("a < b && c > \"d\""));
            Assert.Contains("a &lt; b &amp;&amp; c &gt; &quot;d&quot;", html);
        }

        [Fact]
        public void StringResultIsHtmlEncodedAndLineBreaksAreKept()
        {
            var html = HtmlRenderer.RenderObject("1 < 2\n3");
            Assert.Contains("1 &lt; 2<br/>3", html);
        }

        [Fact]
        public void StyleAttributeIsHtmlEncoded()
        {
            var node = new Node { Style = NodeStyles.ColorSwatchLarge, Text = "red\"><script>" };
            var html = HtmlRenderer.RenderObject(node);
            Assert.DoesNotContain("<script>", html);
        }

        [Fact]
        public void SearchLinkAddressCanBeDecodedByPage()
        {
            // The page reads the query from its address with decodeURIComponent, which leaves "+" as it is.
            var html = HtmlRenderer.RenderObject(NodeFactory.SearchLink("30 ounces to grams + 1"));
            Assert.Contains("href=\"?30%20ounces%20to%20grams%20%2B%201\"", html);
        }

        [Fact]
        public void SearchLinkTextIsEscapedInScript()
        {
            var html = HtmlRenderer.RenderObject(NodeFactory.SearchLink("a\"b\\c\nd"));
            Assert.Contains("onclick=\"searchFor(&quot;a\\&quot;b\\\\c\\nd&quot;);return false;\"", html);
        }

        [Theory]
        [InlineData("1.2.3.4", "1.2.3.4")]
        [InlineData("1.2.3.4:5678", "1.2.3.4")]
        [InlineData("2001:db8::1", "2001:db8::1")]
        [InlineData("[2001:db8::1]:443", "2001:db8::1")]
        [InlineData("1.2.3.4, 10.0.0.1", "1.2.3.4")]
        [InlineData("not an address", "Cannot determine IP address")]
        [InlineData(null, "Cannot determine IP address")]
        public async Task IpAddressIsReadFromForwardedForHeader(string forwardedFor, string expected)
        {
            var response = await GetResponse("ip", forwardedFor);
            Assert.Contains("Your IP address:", response);
            Assert.Contains(expected, response);
            Assert.DoesNotContain("exception", response);

            // A line break inside a table is displayed above the table.
            Assert.DoesNotContain("<br/>", response);
        }
    }
}
