using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using Xunit;

namespace QuickInfo.Tests
{
    /// <summary>
    /// The site on a port of this computer, and a browser to open its page in.
    /// The browser is the Edge or the Chrome that is installed on the computer: no browser is
    /// downloaded. On a computer without one of them <see cref="Browser"/> is null, and the
    /// tests of the page do nothing.
    /// </summary>
    public sealed class PageFixture : IAsyncLifetime
    {
        private WebApplicationFactory<Program> application;
        private IPlaywright playwright;

        public IBrowser Browser { get; private set; }

        public string Address { get; private set; }

        public async Task InitializeAsync()
        {
            application = new WebApplicationFactory<Program>();
            application.UseKestrel(0);
            application.StartServer();
            Address = application.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>().Addresses.First();

            try
            {
                playwright = await Playwright.CreateAsync();
            }
            catch (Exception)
            {
                // the files of Playwright are not in the output folder
                return;
            }

            foreach (var channel in new[] { "msedge", "chrome" })
            {
                try
                {
                    Browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Channel = channel, Headless = true });
                    return;
                }
                catch (PlaywrightException)
                {
                    // this browser is not installed
                }
            }
        }

        public async Task DisposeAsync()
        {
            if (Browser != null)
            {
                await Browser.DisposeAsync();
            }

            playwright?.Dispose();

            if (application != null)
            {
                await application.DisposeAsync();
            }
        }
    }

    /// <summary>
    /// Tests of the script of the page (scripts.js) in a browser.
    /// </summary>
    public class PageTests : IClassFixture<PageFixture>
    {
        private readonly PageFixture fixture;

        public PageTests(PageFixture fixture)
        {
            this.fixture = fixture;
        }

        /// <summary>
        /// Opens the page in a new browser profile, with an empty list of queries.
        /// Returns null if the computer has no browser for the tests.
        /// </summary>
        /// <param name="requests">The queries that the page sends to the server are added to this list.</param>
        private async Task<IPage> Open(string path = "", List<string> requests = null, ColorScheme colorScheme = ColorScheme.Light)
        {
            if (fixture.Browser == null)
            {
                return null;
            }

            var context = await fixture.Browser.NewContextAsync(new BrowserNewContextOptions { ColorScheme = colorScheme });

            // Only the site itself is loaded: the analytics script of the page is not requested,
            // so the tests need no network and are not counted as visits.
            await context.RouteAsync("**/*", async route =>
            {
                var uri = new Uri(route.Request.Url);
                if (!uri.IsLoopback)
                {
                    await route.AbortAsync();
                    return;
                }

                if (requests != null && uri.AbsolutePath.StartsWith("/api/answers", StringComparison.OrdinalIgnoreCase))
                {
                    requests.Add(Uri.UnescapeDataString(uri.Query.Substring("?query=".Length)));
                }

                await route.ContinueAsync();
            });

            var page = await context.NewPageAsync();
            await page.GotoAsync(fixture.Address + "/" + path);

            // a typed query is stored after this many milliseconds; the page waits 1500
            await page.EvaluateAsync("historyDelay = 150");
            return page;
        }

        private static ILocator Box(IPage page) => page.Locator("#inputBox");

        private static ILocator Output(IPage page) => page.Locator("#outputDiv");

        private static Task<string[]> GetHistory(IPage page)
        {
            return page.EvaluateAsync<string[]>("JSON.parse(localStorage.getItem('quickinfo.history') || '[]')");
        }

        private static async Task WaitForHistory(IPage page, params string[] expected)
        {
            // the list is written a moment after the result is displayed
            for (int i = 0; i < 50; i++)
            {
                if ((await GetHistory(page)).SequenceEqual(expected))
                {
                    return;
                }

                await Task.Delay(100);
            }

            Assert.Equal(expected, await GetHistory(page));
        }

        [Fact]
        public async Task QueriesAreStoredAndListed()
        {
            var page = await Open();
            if (page == null)
            {
                return;
            }

            // nothing is displayed for the empty box, although it has the focus
            Assert.Equal("", (await Output(page).InnerTextAsync()).Trim());
            Assert.True(await Box(page).EvaluateAsync<bool>("box => document.activeElement === box"));

            // a query that is entered with the Enter key is stored at once
            await Box(page).FillAsync("red");
            await Box(page).PressAsync("Enter");
            await Assertions.Expect(Output(page)).ToContainTextAsync("RGB(255,0,0) = #F00");
            await WaitForHistory(page, "red");

            // a query that is typed is stored when its result stays, and a longer query replaces it
            await Box(page).FillAsync("26.2 miles");
            await Assertions.Expect(Output(page)).ToContainTextAsync("26.2 miles = 42164.8128 m");
            await WaitForHistory(page, "26.2 miles", "red");
            await Box(page).FillAsync("26.2 miles in km");
            await Assertions.Expect(Output(page)).ToContainTextAsync("26.2 miles = 42.1648128 km");
            await WaitForHistory(page, "26.2 miles in km", "red");

            // Enter in the empty box displays the list, and Enter again removes it
            await Box(page).FillAsync("");
            await Assertions.Expect(Output(page)).ToBeEmptyAsync();
            await Box(page).PressAsync("Enter");
            await Assertions.Expect(page.Locator(".historyLink")).ToHaveTextAsync(new[] { "26.2 miles in km", "red" });
            await Box(page).PressAsync("Enter");
            await Assertions.Expect(Output(page)).ToBeEmptyAsync();

            // a click in the empty box displays the list; a click on a query runs it and moves it to the start
            await Box(page).ClickAsync();
            await page.Locator(".historyLink", new PageLocatorOptions { HasTextString = "red" }).ClickAsync();
            await Assertions.Expect(Box(page)).ToHaveValueAsync("red");
            await Assertions.Expect(Output(page)).ToContainTextAsync("RGB(255,0,0) = #F00");
            await WaitForHistory(page, "red", "26.2 miles in km");

            // the Up and Down arrow keys display the stored queries one by one
            await Box(page).PressAsync("ArrowUp");
            await Assertions.Expect(Box(page)).ToHaveValueAsync("26.2 miles in km");
            await Box(page).PressAsync("ArrowUp");
            await Assertions.Expect(Box(page)).ToHaveValueAsync("26.2 miles in km");
            await Box(page).PressAsync("ArrowDown");
            await Assertions.Expect(Box(page)).ToHaveValueAsync("red");
            await Assertions.Expect(Output(page)).ToContainTextAsync("RGB(255,0,0) = #F00");

            // the × of a query removes it from the list
            await Box(page).FillAsync("");
            await Box(page).PressAsync("Enter");
            var item = page.Locator(".historyItem", new PageLocatorOptions { HasTextString = "26.2 miles in km" });
            await item.HoverAsync();
            await item.Locator(".historyRemove").ClickAsync();
            await Assertions.Expect(page.Locator(".historyLink")).ToHaveTextAsync(new[] { "red" });
            await WaitForHistory(page, "red");

            // "Clear the list" asks first
            page.Dialog += async (_, dialog) => await dialog.AcceptAsync();
            await page.Locator("a[data-action=clearHistory]").ClickAsync();
            await Assertions.Expect(Output(page)).ToContainTextAsync("No recent queries.");
            await WaitForHistory(page);
        }

        private const string Token = "eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxMjMiLCJleHAiOjE3MDAwMDAwMDB9.c2ln";

        [Theory]
        [InlineData(Token)]
        [InlineData("Bearer " + Token)]
        public async Task TokenIsDecodedInPage(string query)
        {
            var requests = new List<string>();
            var page = await Open(requests: requests);
            if (page == null)
            {
                return;
            }

            await Box(page).FillAsync(query);
            await Box(page).PressAsync("Enter");
            await Assertions.Expect(Output(page)).ToContainTextAsync("The token is not sent to the server.");

            // the same text as the answer of the server (see Jwt.cs), and a note below it
            var text = System.Text.RegularExpressions.Regex.Replace(await Output(page).InnerTextAsync(), @"\s+", " ");
            Assert.Equal(
                "Header { \"alg\": \"HS256\" } Payload { \"sub\": \"123\", \"exp\": 1700000000 } " +
                "Expires: 2023-11-14T22:13:20Z (expired) The signature is not verified. " +
                "Decoded in this browser. The token is not sent to the server.",
                text.Trim());

            // not sent, not stored, and not written into the address
            await Task.Delay(500);
            Assert.Empty(requests);
            Assert.Empty(await GetHistory(page));
            Assert.Equal("/", new Uri(page.Url).PathAndQuery);
        }

        [Fact]
        public async Task TokenOfAddressIsRemovedFromAddress()
        {
            var requests = new List<string>();
            var page = await Open("?" + Token, requests);
            if (page == null)
            {
                return;
            }

            await Assertions.Expect(Box(page)).ToHaveValueAsync(Token);
            await Assertions.Expect(Output(page)).ToContainTextAsync("The signature is not verified.");
            Assert.Equal("/", new Uri(page.Url).PathAndQuery);
            Assert.Empty(requests);
        }

        [Theory]
        // made-up texts in the usual forms of secrets
        [InlineData("ghp_a1B2a1B2a1B2a1B2a1B2a1B2a1B2a1B2a1B2", "GitHub token")]
        [InlineData("AKIAABCD1234ABCD1234", "AWS access key")]
        [InlineData("Server=db;User Id=sa;Password=hunter2;", "connection string with a password")]
        [InlineData("https://user:hunter2@example.com/path", "address with a password")]
        [InlineData("-----BEGIN RSA PRIVATE KEY----- MIIB", "private key")]
        [InlineData("Bearer abcdefghijklmnopqrstuvwxyz012345", "bearer token")]
        // the form of a token whose payload is not a JSON object, and a token beside another query
        [InlineData("eyJhbGciOiJIUzI1NiJ9.aGVsbG8.c2ln", "JSON Web Token")]
        [InlineData("255|" + Token, "JSON Web Token")]
        public async Task SecretIsNotSent(string query, string kind)
        {
            var requests = new List<string>();
            var page = await Open(requests: requests);
            if (page == null)
            {
                return;
            }

            await Box(page).FillAsync(query);
            await Box(page).PressAsync("Enter");
            await Assertions.Expect(Output(page)).ToHaveTextAsync("This text looks like a secret (" + kind + "). It was not sent to the server.");

            await Task.Delay(500);
            Assert.Empty(requests);
            Assert.Empty(await GetHistory(page));
            Assert.Equal("/", new Uri(page.Url).PathAndQuery);
        }

        [Theory]
        // texts that are near the forms of secrets
        [InlineData("SGVsbG8=")]
        [InlineData("https://example.com/a?x=1&y=2")]
        [InlineData("md5 hello")]
        [InlineData("Server=db")]
        [InlineData("sk-8")]
        public async Task QueryThatIsNotSecretIsSent(string query)
        {
            var requests = new List<string>();
            var page = await Open(requests: requests);
            if (page == null)
            {
                return;
            }

            await Box(page).FillAsync(query);
            await Box(page).PressAsync("Enter");
            for (int i = 0; i < 50 && !requests.Contains(query); i++)
            {
                await Task.Delay(100);
            }

            Assert.Contains(query, requests);
        }

        [Fact]
        public async Task PasswordsAreGeneratedInPage()
        {
            var requests = new List<string>();
            var page = await Open(requests: requests);
            if (page == null)
            {
                return;
            }

            await Box(page).FillAsync("password 24");
            await Box(page).PressAsync("Enter");
            await Assertions.Expect(Output(page)).ToContainTextAsync("The passwords are not sent to the server.");

            var passwords = await page.Locator("#outputDiv td.fixed").AllInnerTextsAsync();
            Assert.Equal(3, passwords.Count);
            Assert.All(passwords, password => Assert.Equal(24, password.Length));

            // Enter again: other passwords
            await Box(page).PressAsync("Enter");
            Assert.NotEqual(passwords, await page.Locator("#outputDiv td.fixed").AllInnerTextsAsync());

            Assert.Empty(requests);
        }

        [Theory]
        // the address that a browser opens for a query typed in its address bar: "+" is a space
        [InlineData("?q=3+tsp+in+tbsp", "3 tsp in tbsp", "3 tsp = 1 tbsp")]
        [InlineData("?q=1%2B2", "1+2", "3")]
        // the address that the page writes
        [InlineData("?3%20tsp%20in%20tbsp", "3 tsp in tbsp", "3 tsp = 1 tbsp")]
        [InlineData("?1+2", "1+2", "3")]
        public async Task QueryOfAddressIsAnswered(string address, string query, string answer)
        {
            var page = await Open(address);
            if (page == null)
            {
                return;
            }

            await Assertions.Expect(Box(page)).ToHaveValueAsync(query);
            await Assertions.Expect(Output(page)).ToHaveTextAsync(answer);
        }

        [Fact]
        public async Task LateAnswerOfEarlierQueryIsNotDisplayed()
        {
            var page = await Open();
            if (page == null)
            {
                return;
            }

            // the answer to the first query arrives after the answer to the second one
            await page.RouteAsync("**/api/answers/**", async route =>
            {
                if (route.Request.Url.Contains("111"))
                {
                    await Task.Delay(1500);
                }

                await route.ContinueAsync();
            });

            await Box(page).FillAsync("111+1");
            await Box(page).PressAsync("Enter");
            await Box(page).FillAsync("2+2");
            await Box(page).PressAsync("Enter");
            await Assertions.Expect(Output(page)).ToHaveTextAsync("4");

            await Task.Delay(2500);
            await Assertions.Expect(Output(page)).ToHaveTextAsync("4");
            Assert.EndsWith("?2%2B2", page.Url);
        }

        [Fact]
        public async Task DemoHasButtons()
        {
            var page = await Open();
            if (page == null)
            {
                return;
            }

            var bar = page.Locator("#demoBar");
            var counter = page.Locator("#demoCounter");
            await Assertions.Expect(bar).ToBeHiddenAsync();

            // each query of the demo is displayed for a long time, so that the test controls the demo
            int count = await page.EvaluateAsync<int>("terms.length");
            await page.EvaluateAsync("demoDelay = 100000; startDemo()");
            await Assertions.Expect(bar).ToBeVisibleAsync();
            await Assertions.Expect(counter).ToHaveTextAsync("1 / " + count);
            await Assertions.Expect(Box(page)).ToHaveValueAsync("color");
            await Assertions.Expect(page.Locator("#demoPrevious")).ToBeDisabledAsync();
            await Assertions.Expect(page.Locator("#demoPlay")).ToHaveAttributeAsync("title", "Pause");

            // Next and Previous
            await page.Locator("#demoNext").ClickAsync();
            await Assertions.Expect(counter).ToHaveTextAsync("2 / " + count);
            await Assertions.Expect(Box(page)).ToHaveValueAsync("lightpink");
            await page.Locator("#demoNext").ClickAsync();
            await page.Locator("#demoPrevious").ClickAsync();
            await Assertions.Expect(counter).ToHaveTextAsync("2 / " + count);

            // Pause and Play: while the demo plays, the next query is displayed after the delay
            await page.Locator("#demoPlay").ClickAsync();
            await Assertions.Expect(page.Locator("#demoPlay")).ToHaveAttributeAsync("title", "Play");
            await page.EvaluateAsync("demoDelay = 200");
            await Task.Delay(600);
            await Assertions.Expect(counter).ToHaveTextAsync("2 / " + count);
            await page.Locator("#demoPlay").ClickAsync();
            await Assertions.Expect(counter).Not.ToHaveTextAsync("2 / " + count);
            await page.Locator("#demoPlay").ClickAsync();
            await Assertions.Expect(page.Locator("#demoPlay")).ToHaveAttributeAsync("title", "Play");

            // paused: the same query stays
            string paused = await counter.InnerTextAsync();
            await Task.Delay(600);
            await Assertions.Expect(counter).ToHaveTextAsync(paused);

            // Page Down and Page Up
            string before = await counter.InnerTextAsync();
            await page.Keyboard.PressAsync("PageDown");
            await Assertions.Expect(counter).Not.ToHaveTextAsync(before);
            await page.Keyboard.PressAsync("PageUp");
            await Assertions.Expect(counter).ToHaveTextAsync(before);

            // text that the user types pauses the demo and is answered
            await Box(page).FillAsync("1+1");
            await Assertions.Expect(Output(page)).ToHaveTextAsync("2");
            await Assertions.Expect(bar).ToBeVisibleAsync();

            // the last query stays, and Play starts the demo again
            await page.EvaluateAsync("showDemoTerm(terms.length - 1)");
            await Assertions.Expect(counter).ToHaveTextAsync(count + " / " + count);
            await Assertions.Expect(page.Locator("#demoNext")).ToBeDisabledAsync();
            await page.EvaluateAsync("demoDelay = 100000");
            await page.Locator("#demoPlay").ClickAsync();
            await Assertions.Expect(counter).ToHaveTextAsync("1 / " + count);

            // Stop removes the buttons, and the query stays
            await page.Locator("#demoStop").ClickAsync();
            await Assertions.Expect(bar).ToBeHiddenAsync();
            await Assertions.Expect(Box(page)).ToHaveValueAsync("color");

            // the queries of the demo are not stored, and the query of the user is
            await WaitForHistory(page, "1+1");
        }

        [Fact]
        public async Task DemoStartsFromAddress()
        {
            var page = await Open("?demo");
            if (page == null)
            {
                return;
            }

            await Assertions.Expect(page.Locator("#demoBar")).ToBeVisibleAsync();
            await Assertions.Expect(page.Locator("#demoCounter")).ToContainTextAsync("1 / ");
            await page.Keyboard.PressAsync("Escape");
            await Assertions.Expect(page.Locator("#demoBar")).ToBeHiddenAsync();
        }

        [Fact]
        public async Task HelpIsFilteredByText()
        {
            var page = await Open();
            if (page == null)
            {
                return;
            }

            await Box(page).FillAsync("?");
            await Box(page).PressAsync("Enter");
            await Assertions.Expect(page.Locator(".apiHint")).ToBeVisibleAsync();
            await Assertions.Expect(Output(page)).ToContainTextAsync("15% of 80");

            // the link of the note below the help
            await page.Locator(".helpNote a").ClickAsync();
            await Assertions.Expect(Box(page)).ToHaveValueAsync("? color");
            await Assertions.Expect(Output(page)).ToContainTextAsync("#fff on #777");
            await Assertions.Expect(Output(page)).Not.ToContainTextAsync("15% of 80");
            await Assertions.Expect(page.Locator(".apiHint")).ToHaveCountAsync(0);
        }

        [Theory]
        [InlineData(ColorScheme.Light, "rgb(255, 255, 255)", "rgb(0, 0, 0)")]
        [InlineData(ColorScheme.Dark, "rgb(30, 30, 30)", "rgb(212, 212, 212)")]
        public async Task PageHasLightAndDarkTheme(ColorScheme colorScheme, string background, string color)
        {
            var page = await Open(colorScheme: colorScheme);
            if (page == null)
            {
                return;
            }

            // without a background of its own the body is displayed on the white canvas
            string actualBackground = await page.EvaluateAsync<string>("getComputedStyle(document.body).backgroundColor");
            if (colorScheme == ColorScheme.Light)
            {
                Assert.Contains(actualBackground, new[] { background, "rgba(0, 0, 0, 0)" });
            }
            else
            {
                Assert.Equal(background, actualBackground);
            }

            Assert.Equal(color, await page.EvaluateAsync<string>("getComputedStyle(document.body).color"));
        }

        [Fact]
        public async Task PhoneKeyboardDoesNotChangeQuery()
        {
            var page = await Open();
            if (page == null)
            {
                return;
            }

            var box = Box(page);
            await Assertions.Expect(box).ToHaveAttributeAsync("autocapitalize", "off");
            await Assertions.Expect(box).ToHaveAttributeAsync("autocorrect", "off");
            await Assertions.Expect(box).ToHaveAttributeAsync("spellcheck", "false");
        }
    }
}
