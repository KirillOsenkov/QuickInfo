using System;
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
