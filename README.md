# http://quickinfo.io
Extensible set of little one-off features that Google or Bing are missing, such as color and unit conversions, etc.

[![NuGet package](https://img.shields.io/nuget/v/GuiLabs.QuickInfo.svg)](https://nuget.org/packages/GuiLabs.QuickInfo)

![screenshot](https://github.com/KirillOsenkov/QuickInfo/raw/main/docs/Demo.gif)

Demo: [http://quickinfo.io/?demo](http://quickinfo.io/?demo)

## Motivation

There is a class of search engine queries that search engines aren't great at without dedicated support. These queries have exactly one well-defined answer that is computable or readily available. Search engines by default just show a list of (often poor quality and full of ads) websites instead of showing the answer directly as you type.

Search engines are getting better at it by implementing dedicated "answer" UI, without the need to visit any websites. Examples are calculator, unit conversions, currency exchange rates, stock tickers, etc. But sometimes they still fail, for instance as of October 2015 search engines don't return satisfactory results for RGB(23,175,195). If you have to visit a site for an answer like this, the search engines have failed here.

Quickinfo.io attempts to fill the gap when the search engine doesn't provide an "answer", or their answer is not satisfactory. One should note that http://duckduckgo.com is known for its great extensive collection of answers. http://wolframalpha.com is another example of an "answer" website, which gives great answers, but it also doesn't cover many scenarios, and is also too slow to be useful as a quick one-off lookup tool (doesn't provide results in real-time as you type). I like the vision of Wolfram Alpha, but it is still not extensible by me (I can't plug my own one-off solutions). I want a platform where I can easily add new answers myself using a very simple C# extensibility API. [http://duckduckgo.com](http://duckduckgo.com)'s answers collection is impressive, but there is no easy extensibility in C#.

All the answers on http://quickinfo.io are instant as-you-type results, no need for the search button.

## Currently supported answers

1. Unit conversions:
   1. Weight: pounds to kg and vice versa (`190 pounds`, `200lb`, `43 kg in lb`)
   1. Temperature: fahrenheit/celsius (`75f`, `75 f`, `75 fahrenheit`, `23c`, `23 c`, `23 c to f`)
   1. Distance: `12 miles`, `100 miles in km`
   1. Speed: `60 mph`, `10 km/s in mph`
   1. Volume: `5 gallons in m3`, `3 tsp in tbsp`, `100 ml in oz`
   1. Area: `1670 sq.ft`
   1. Fuel efficiency (`29mpg`)
   1. Sums of values with units: `1 km + 500 m`, `2 cups + 3 tbsp`
1. Currency: `150 EUR in USD`, `AED 952 in USD`, `100 rupees in dollars`
1. Hex/decimal/binary (just type a number): `79`, `0x42a`, `0b101010`
1. Ascii table `ascii`, a control code by its number, abbreviation or escape sequence: `13`, `CR`, `\r`
1. List of colors: `color`, `colors`
1. Color conversions - convert an RGB triplet to Hex color or hex color to RGB (`23 145 175`, `#eeaaf0`); HSL, HSV, CMYK and OKLCH are displayed for every color and are read as well: `hsl(210, 50%, 40%)`, `oklch(0.6 0.15 250)`
1. Contrast ratio of two colors and the WCAG levels that it meets: `#fff on #777`, `white on navy`
1. Factor an integer below 2^64: `2520`, `1000000007`
1. Generate a random Guid `guid`, or several: `guid 5`; paste a Guid to see its version, its time and its other formats
1. Random passwords: `password`, `password 32` (the web page generates them in the browser and does not send the query)
1. Random things: `d20`, `2d6+3`, `coin`, `random 1 100`, `pick pizza, sushi, tacos`, `shuffle a b c`, `lorem 50`
1. My IP address `ip`
1. Math/arithmetic expressions `(24 * 365) * 4 - 1`, `22/7 - pi`, `rnd`, `Random(100)`. Expressions of numbers are calculated without rounding: `2^64`, `1 << 20`, `20!`, `0.1 + 0.2`. Bits of integers: `0xFF00 and 0x0FF0`, `or`, `xor`, `not`
1. Fractions in Unicode characters: `2/16` is ²⁄₁₆ and ⅛, `0.125` is ⅛
1. Percentages: `15% of 80`, `20 is what % of 50`, `80 + 15%`, `% change from 50 to 60`
1. Quick sum/average/median/standard deviation/product of a list of numbers, sort a list (separated by space or comma) `3 7 21 3 3 2 11`
1. Dates: `utc`, `unix time`, `1700000000`, `2024-03-01 10:00 +02:00`, `days until 2030-01-01`, `2024-03-01 to 2024-12-25`, `today + 90 days`
1. Time zones: `3pm PST in CET`, `2026-12-25 10:00 Tokyo in Seattle`, `time in Tokyo`
1. Cron expressions in words, with their next times: `*/5 * * * *`, `0 9 * * MON-FRI`
1. .NET format strings: `format 1234.5 N2`, `now:yyyy-MM-dd HH:mm`, and a table of them: `format`
1. Chinese: paste Chinese text for its words, pinyin and meanings; find a word by pinyin (`ni hao`, `pinyin shi`) or by meaning (`hello in chinese`); pinyin of several words (`ni hao ma`, `wo3 ai4 ni3`, `pinyin nihaoma`) is split into words, with the most likely reading first
1. Unicode: type a codepoint to see what char it is: `U+2021` `\u3333`; type a word of a character name: `cherries`; paste an emoji to see its code points
1. Emoji by name or keyword, including the emoji that are sequences of several code points: `lime`, `phoenix`, `polar bear`, `flag ukraine`, `citrus`, `lol`; `emoji` lists the groups, `emoji food-fruit` lists a group, `emoji lol` finds emoji only
1. Text in Unicode styles: `fancy Quick Info`, `zalgo Quick Info`
1. Text faces: `shrug`, `disapproval`, `table flip`; all of them: `smile`
1. Url decode: `2%20%2B%203` shows the original string (fun exercise: `2%2525252520%252525252B%25252525205`)
1. Base64: `base64 Hello`, `SGVsbG8=`; a JSON Web Token is decoded when it is pasted (the web page decodes it in the browser and does not send it)
1. HTML entities: `&quot;`, `html entities`
1. Hashes of a text: `md5 hello`, `sha256 hello`, `crc32 hello`, `hash hello`
1. Networks in CIDR notation: `192.168.1.0/24`, `2001:db8::/32`
1. NATO phonetic alphabet: `nato quick`
1. Windows error codes by number or by name: `0x80004005`, `E_FAIL`, `ERROR_ACCESS_DENIED`

Type `?` for help, or `? color` for the help entries with a text.

Press Enter or click in the empty box for the list of your last 100 queries; the Up and Down arrow keys display them one by one. The list is stored in the browser and is not sent to the server.

A query that looks like a secret is not sent to the server, not stored in the list and not written into the address of the page: a JSON Web Token, a private key, a token of GitHub, GitLab, Slack or npm, an API key, a connection string or an address with a password. This is a simple check of the usual forms of these texts, and it does not recognize every secret.

The demo ([http://quickinfo.io/?demo](http://quickinfo.io/?demo), or type `demo`) has buttons for Previous, Pause/Play, Next and Stop, and a counter of its queries.

The page has a light and a dark theme, for the setting of the system, and it can be added to the home screen of a phone.

## Search engine of the browser

The site has an [OpenSearch](https://developer.mozilla.org/en-US/docs/Web/XML/Guides/OpenSearch) description, so a browser can add it as a search engine. The address of a query is `http://quickinfo.io/?q=query`.

## Web API

`http://quickinfo.io/api/answers?query=255` returns the answers as the HTML that the page displays. Add `&format=text` for plain text or `&format=json` for JSON (the `Accept` header `text/plain` or `application/json` does the same):

```
> curl "http://quickinfo.io/api/answers?query=guid&format=text"
7f0c9d0e-4a53-4c8e-9a51-0f3a1c7c1d2b
7F0C9D0E-4A53-4C8E-9A51-0F3A1C7C1D2B
```

The JSON has the name of each processor that has an answer, the answer as text and the answer as a tree of nodes. Several queries are separated by `|`, and the JSON is then an array with one object for each query.

## Historical information

It all started when I caught myself using the Windows Calc to convert a hex color to RGB. I thought to myself: _this is ridiculous_, I'm sitting in front of a supercomputer and punching buttons one by one instead of getting an immediate answer as I type it in.

I kept catching myself, _how do I generate a random Guid from command line_? _Which is a good unit-converter app without ads_? _What is 130000 * (96 - 36) / 192_? I've realized that there are apps and websites to answer all these, but it will take me longer to find a good app than to calculate the answer myself.

So I got into the mindset of "does this question have a single, well defined, computable answer"? "Can I type the question into a simple search box and expect a computer to give an immediate result?" Turns out, this class of questions is more expansive than one might think. I'm thinking of adding ToString() syntax for DateTime, string.Format cheat sheet, some man pages that I often look up, basically make carefully curated information easily accessible from a simple search box. I think it'll be beneficial to centralize all these little lookup utilities and make it so I can customize and extend it to fit my needs.

## API and architecture

The core library of answers is in QuickInfo.dll, available as a NuGet package here: https://nuget.org/packages/GuiLabs.QuickInfo. There are multiple front-ends such as QuickInfoWeb (that powers http://quickinfo.io) and Info.exe (console app). Here's how the console app instantiates the engine and gets the answers for the search string:
https://github.com/KirillOsenkov/QuickInfo/blob/6b5b0ace7e43e1b281a30f0dcf20af3edefc9149/src/Info/Program.cs#L11-L31

The result objects returned from the API are an abstract object model:
https://github.com/KirillOsenkov/QuickInfo/blob/master/src/QuickInfo/Dom/Node.cs

Basically Node has a set of attributes (name/value pairs) and an optional List of child nodes. HtmlRenderer in QuickInfoWeb project then renders Html responses by visiting the Node tree of the results. TextRenderer in QuickInfo.dll visits the Node tree and returns plain text, which the Info.exe console app prints to the console and the web API returns for `format=text`.

## Contributing

Feel free to open issues to suggest/propose ideas. If you want to contribute a PR, please open an issue first so we can discuss. I will consider accepting high quality pull requests, however in each case I will decide whether the PR adds a solution that fits the spirit of what I want to achieve. Sorry if I decline too specific or exotic functionality. I also can't add answers that won't be useful to the majority of users.

Longer term I want to think about letting people easily add their own answers (and store them in their own private account, like OneNote), but this is far out in the future and I'm not sure I have the time and resources to maintain that.

