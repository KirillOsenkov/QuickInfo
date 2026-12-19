using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using static QuickInfo.HtmlFactory;

namespace QuickInfo.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AnswersController : ControllerBase
    {
        private const string TextFormat = "text";
        private const string JsonFormat = "json";

        private static readonly JsonSerializerOptions jsonOptions = new JsonSerializerOptions
        {
            // The response is JSON and not a part of an HTML page: text in other scripts,
            // "<" and "&" are written as they are and not as \u escapes.
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            WriteIndented = true
        };

        /// <summary>
        /// Returns the answers to a query.
        /// </summary>
        /// <param name="query">The query. Several queries are separated by "|".</param>
        /// <param name="format">
        /// "text" for plain text, "json" for JSON, and nothing for the HTML that the web page displays.
        /// Without it, the Accept header "text/plain" or "application/json" selects the format.
        /// </param>
        [HttpGet]
        public IActionResult Get([FromQuery] string query, [FromQuery] string format = null)
        {
            // See [Parameters binding removes whitespace](https://github.com/dotnet/aspnetcore/issues/29948#issuecomment-1163905512)
            query = Request.Query[nameof(query)];
            format = GetFormat(format);

            Response.Headers.Append("Cache-Control", new[] { "no-cache" });
            Response.Headers.Append("Pragma", new[] { "no-cache" });
            Response.Headers.Append("Expires", new[] { "-1" });
            Response.Headers.Append("Access-Control-Allow-Origin", new[] { "*" });
            Response.Headers.Append("Access-Control-Allow-Headers", new[] { "Content-Type" });

            if (format == TextFormat || format == JsonFormat)
            {
                return GetTextOrJson(query, format);
            }

            string result = null;
            try
            {
                result = GetResponse(Instance, query, Request);
            }
            catch (Exception ex)
            {
                var text = DivClass(Escape(ex.ToString()), "exceptionStack");
                text = text + Div("<br/>Please open a new issue at " + A("https://github.com/KirillOsenkov/QuickInfo/issues/new") + " and paste the exception text above. Thanks and sorry for the inconvenience!");
                result = DivClass(text, "exception");
            }

            // The page reads the HTML as text and sets it as the content of an element.
            return Content(result, "text/plain; charset=utf-8");
        }

        private string GetFormat(string format)
        {
            if (!string.IsNullOrEmpty(format))
            {
                return format.Trim().ToLowerInvariant();
            }

            var accept = Request.Headers.Accept.ToString().Trim();
            if (string.Equals(accept, "text/plain", StringComparison.OrdinalIgnoreCase))
            {
                return TextFormat;
            }

            if (string.Equals(accept, "application/json", StringComparison.OrdinalIgnoreCase))
            {
                return JsonFormat;
            }

            return null;
        }

        private IActionResult GetTextOrJson(string input, string format)
        {
            bool isJson = format == JsonFormat;
            string contentType = isJson ? "application/json; charset=utf-8" : "text/plain; charset=utf-8";

            try
            {
                var queries = SplitQueries(input);
                var answers = queries.Select(q => (query: q, results: GetResults(Instance, q, Request))).ToArray();

                string content;
                if (isJson)
                {
                    var objects = answers.Select(a => ToJson(a.query, a.results)).ToArray();

                    // one object for one query, and an array of objects for queries separated by "|"
                    content = JsonSerializer.Serialize(objects.Length == 1 ? objects[0] : (object)objects, jsonOptions);
                }
                else if (answers.Length == 1)
                {
                    content = TextRenderer.Render(answers[0].results);
                }
                else
                {
                    // each query on a line that starts with "> ", and its answers after it
                    content = string.Join(
                        Environment.NewLine + Environment.NewLine,
                        answers.Select(a => "> " + a.query + Environment.NewLine + TextRenderer.Render(a.results)));
                }

                return Content(content, contentType);
            }
            catch (Exception ex)
            {
                string content = isJson
                    ? JsonSerializer.Serialize(new Dictionary<string, object> { ["error"] = ex.ToString() }, jsonOptions)
                    : ex.ToString();
                var result = Content(content, contentType);
                result.StatusCode = StatusCodes.Status500InternalServerError;
                return result;
            }
        }

        private static Dictionary<string, object> ToJson(string query, IEnumerable<(string processorName, object resultNode)> results)
        {
            return new Dictionary<string, object>
            {
                ["query"] = query,
                ["answers"] = results.Select(r => new Dictionary<string, object>
                {
                    ["processor"] = r.processorName,
                    ["name"] = Engine.GetDisplayName(r.processorName),
                    ["text"] = TextRenderer.Render(r.resultNode),
                    ["result"] = NodeToJson(r.resultNode)
                }).ToArray()
            };
        }

        /// <summary>
        /// Converts a result to objects that are written as JSON: a text is a string, a list is an
        /// array, and a node is an object with the properties of the node that have a value.
        /// </summary>
        private static object NodeToJson(object result)
        {
            switch (result)
            {
                case string text:
                    return text;
                case Node node:
                    var properties = new Dictionary<string, object>();
                    AddProperty(properties, "kind", node.Kind);
                    AddProperty(properties, "style", node.Style);
                    AddProperty(properties, "text", node.Text);
                    AddProperty(properties, "link", node.Link);
                    AddProperty(properties, "searchLink", node.SearchLink);
                    if (node.List != null)
                    {
                        properties["list"] = node.List.Select(item => NodeToJson(item)).ToArray();
                    }

                    return properties;
                case IEnumerable<object> list:
                    return list.Select(item => NodeToJson(item)).ToArray();
                default:
                    return null;
            }
        }

        private static void AddProperty(Dictionary<string, object> properties, string name, string value)
        {
            if (value != null)
            {
                properties[name] = value;
            }
        }

        private static readonly char[] multipleQuerySeparator = new[] { '|' };

        public static Engine Instance { get; } = new Engine(
            typeof(Engine).Assembly,
            typeof(Ip).Assembly);

        private static string[] SplitQueries(string input)
        {
            if (string.IsNullOrEmpty(input))
            {
                return new[] { "" };
            }

            if (input.IndexOf('|') == -1)
            {
                return new[] { input };
            }

            return input.Split(multipleQuerySeparator, StringSplitOptions.RemoveEmptyEntries);
        }

        private string GetResponse(Engine engine, string input, HttpRequest request = null)
        {
            if (string.IsNullOrEmpty(input))
            {
                return Div("");
            }

            if (input.IndexOf('|') != -1)
            {
                var sb = new StringBuilder();
                sb.AppendLine("<div class=\"answersList\">");
                var multipleQueries = input.Split(multipleQuerySeparator, StringSplitOptions.RemoveEmptyEntries);
                foreach (var singleQuery in multipleQueries)
                {
                    var result = GetSingleResponseWorker(engine, singleQuery, request);
                    if (result == null)
                    {
                        result = DivClass("No results.", "note");
                    }

                    sb.AppendLine("<div class=\"answerBlock\">");
                    sb.AppendLine(DivClass(Escape(singleQuery), "answerBlockHeader"));

                    result = DivClass(result, "singleAnswerSection");

                    sb.AppendLine(result);

                    sb.AppendLine("</div>");
                }

                if (multipleQueries.Length == 0)
                {
                    sb.AppendLine(DivClass("No results.", "note"));
                }

                sb.AppendLine("</div>");

                return sb.ToString();
            }
            else
            {
                var result = GetSingleResponseWorker(engine, input, request);
                if (result == null)
                {
                    result = DivClass($"No results. {SearchLink("Enter ? for help.", "?")}", "note");
                }

                result = DivClass(Environment.NewLine + result, "answersList");

                return result;
            }
        }

        private static IEnumerable<(string processorName, object resultNode)> GetResults(Engine engine, string input, HttpRequest request)
        {
            if (string.IsNullOrEmpty(input))
            {
                return Array.Empty<(string, object)>();
            }

            var query = new WebQuery(input);
            query.Request = request;
            return engine.GetResults(query) ?? Array.Empty<(string, object)>();
        }

        private string GetSingleResponseWorker(Engine engine, string input, HttpRequest request = null)
        {
            var query = new WebQuery(input);
            query.Request = request;

            var results = engine.GetResults(query);
            if (results == null || !results.Any())
            {
                return null;
            }

            var response = HtmlRenderer.RenderObject(results);

            if (query.IsHelp)
            {
                response = DivClass(response, "singleAnswerSection");

                // the notes below the whole help; "? color" displays only the entries with "color"
                if (query.HelpFilter == null)
                {
                    // The list of queries is a feature of the page (see addToHistory in scripts.js).
                    response +=
                        DivClass("Enter " + SearchLink("? color") + " for the help entries with a text.", "helpNote") +
                        DivClass("Press Enter or click in the empty box for the list of your last queries. The Up and Down arrow keys display them one by one.", "helpNote") +
                        GetApiHint();
                }
            }

            return response;
        }

        /// <summary>
        /// The note below the help answers: the addresses that return an answer as plain text and as JSON.
        /// </summary>
        private static string GetApiHint()
        {
            const string textAddress = "api/answers?query=guid&format=text";
            const string jsonAddress = "api/answers?query=guid&format=json";

            // The target is given: with two arguments the call is A(hyperlink, target).
            const string target = "_blank";
            return DivClass(
                "API: " + A(Escape(textAddress), textAddress, target) + " returns an answer as plain text, and " +
                A(Escape("&format=json"), jsonAddress, target) + " returns it as JSON.",
                "apiHint");
        }
    }
}
