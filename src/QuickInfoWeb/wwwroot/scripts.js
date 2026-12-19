// Requests are numbered in the order in which they are sent. A response is displayed
// only if its number is higher than the number of the result on the page, so the
// result of an earlier query is never displayed in place of the result of a later one.
var lastRequestId = 0;
var displayedRequestId = 0;

// the requests that are sent and not answered yet, by number
var pendingRequests = {};

// The result on the page is dimmed when a request is not answered after this many milliseconds.
var pendingDelay = 300;
var pendingTimer = 0;

var debounceTimer = 0;
var demoTimer = 0;
var pageLoaded = false;

// The last queries of this browser are stored in localStorage under this name, the latest first.
// The list is displayed by Enter or by a click in the empty input box.
var historyKey = "quickinfo.history";
var maxHistoryLength = 100;

// A query is added to the list when its result has been on the page for this many milliseconds,
// so that the parts of a query that is still being typed are not added. A query that is
// entered with the Enter key, clicked or pasted is added at once.
var historyDelay = 1500;
var historyTimer = 0;

// the first query of the list, if it was added after the delay: a longer query that starts with it replaces it
var typedHistoryEntry = null;

var historyShown = false;
var inputBoxWasEmptyOnPress = false;

// The load event is raised only after the analytics scripts are loaded,
// and text that is entered before it would be ignored.
if (document.readyState === "loading") {
    document.addEventListener("DOMContentLoaded", onPageLoad);
} else {
    onPageLoad();
}

// also called by the onload attribute of the page
function onPageLoad() {
    if (pageLoaded) {
        return;
    }

    pageLoaded = true;

    window.onresize = onWindowResize;
    window.onpopstate = onPopState;

    updateInputBoxWidth();

    inputBox.focus();

    inputBox.onkeyup = function (e) {
        if (e.keyCode == 13) {
            if (inputBox.value.trim()) {
                addToHistory(inputBox.value, true);
                search(inputBox.value);
            } else {
                // Enter in the empty box displays the list of queries, and Enter again removes it
                if (historyShown) {
                    hideHistory();
                } else {
                    showHistory();
                }
            }
        }
    };

    // The Up and Down arrow keys display the stored queries one by one, as in a command line.
    inputBox.onkeydown = function (e) {
        if ((e.key === "ArrowUp" || e.key === "ArrowDown") && !e.ctrlKey && !e.altKey && !e.shiftKey && !e.metaKey) {
            if (stepThroughHistory(e.key === "ArrowUp" ? 1 : -1)) {
                // without this the caret is moved to the start or to the end of the text
                e.preventDefault();
            }
        }
    };

    document.addEventListener("keydown", onDemoKeyDown);

    inputBox.oninput = function () {
        onSearchChange();
    };

    // A click or a tap in the empty box displays the list of queries. The box has the focus
    // when the page is loaded, so the focus alone does not display the list. A click on the
    // button of the box that clears its text is a click in a box that is not empty yet.
    inputBox.onpointerdown = function () {
        inputBoxWasEmptyOnPress = !inputBox.value.trim();
    };

    inputBox.onclick = function () {
        if (inputBoxWasEmptyOnPress && !inputBox.value.trim() && !historyShown) {
            showHistory();
        }
    };

    document.getElementById("outputDiv").addEventListener("click", onOutputClick);

    if (document.location.search === "?demo") {
        startDemo();
        return;
    }

    if (!document.location.search && inputBox.value) {
        // the text was entered before this function was called, or restored by the browser
        onSearchChange();
        return;
    }

    searchFromCurrentUrl();
}

function searchFromCurrentUrl() {
    searchFor(getQueryFromUrl());
}

function getQueryFromUrl() {
    var query = document.location.search.slice(1);

    // The address that a browser opens for a query typed in its address bar is /?q=query
    // (see OpenSearch.cs), with each space of the query written as "+". An address that
    // the page itself writes has no "=": encodeQuery writes it as %3D.
    if (query.slice(0, 2) === "q=") {
        query = query.slice(2).replace(/\+/g, " ");
    }

    try {
        return decodeURIComponent(query);
    } catch (err) {
        // a percent sign that is not followed by two hex digits
        return query;
    }
}

function encodeQuery(query) {
    // encodeURIComponent throws for a surrogate without its pair
    if (query.toWellFormed) {
        query = query.toWellFormed();
    }

    return encodeURIComponent(query);
}

// this is called from generated onclick handlers on hyperlinks
// it is only needed to avoid the 400ms delay otherwise we could
// just set the inputBox.value
function searchFor(query) {
    pauseDemo();
    historySteps = null;
    addToHistory(query, true);
    showQuery(query);
}

function showQuery(query) {
    if (inputBox.value !== query) {
        inputBox.value = query;
        inputBox.focus();
        updateInputBoxWidth();
    }

    search(query);
}

function onSearchChange() {
    updateInputBoxWidth();
    pauseDemo();
    historySteps = null;
    clearTimeout(debounceTimer);

    var inputBoxText = inputBox.value;

    if (inputBoxText === "demo") {
        startDemo();
        return;
    }

    if (inputBoxText.length > 0) {
        debounceTimer = setTimeout(function () {
            search(inputBox.value);
        }, 400);
    } else {
        search("");
    }
}

async function onPasteClick() {
    inputBox.focus();

    var text;
    try {
        text = await navigator.clipboard.readText();
    } catch (err) {
        displayResults(getNoteHtml(String(err)));
        return;
    }

    if (text && text.length < 1024) {
        searchFor(text);
    }
}

// The demo displays these queries one after another, as a slide show.
var terms = [
    "color",
    "lightpink",
    "lightpink|peachpuff",
    "RGB(23,145,175)",
    "hsl(210, 50%, 40%)",
    "#fff on #777",
    "rnd",
    "rnd * 100",
    "3 * (4 + 5)",
    "e^pi|pi^e",
    "2^64",
    "20!",
    "1 << 20",
    "0xFF00 and 0x0FF0",
    "2/16",
    "0.125",
    "15% of 80",
    "2520",
    "1000000007",
    "0x42a",
    "0b101010",
    "13",
    "404",
    "MCMLXVIII",
    "3.2 7 11 5.5 19.7 0.4",
    "9,1,100,42,0,0,19",
    "167 lb",
    "30 ounces to grams",
    "75 f",
    "26.2 miles",
    "900 ft in yards",
    "1 km + 500 m",
    "60mph",
    "10 km/s in mph",
    "5 gallons in litres",
    "3 tsp in tbsp",
    "100 ml in oz",
    "1670 sq.ft",
    "150 EUR in USD",
    "utc",
    "1700000000",
    "days until 2030-01-01",
    "today + 90 days",
    "3pm PST in CET",
    "time in Tokyo",
    "*/5 * * * *",
    "format 1234.5 N2",
    "now:yyyy-MM-dd HH:mm",
    "guid",
    "guid 5",
    "017f22e2-79b0-7cc3-98c4-dc0c0c07398f",
    "password",
    "d20",
    "coin",
    "pick pizza, sushi, tacos",
    "lorem 30",
    "ascii",
    "cake",
    "lime",
    "pirate flag",
    "eta",
    "\\U0001F352",
    "F0 9F 8D 87",
    "\uD83E\uDD26\uD83C\uDFFE\u200D\u2642\uFE0F",
    "fancy Quick Info",
    "nato quick",
    "shrug",
    "table flip",
    "\u6211\u7684\u623F\u5B50\u5F88\u5927",
    "ni hao",
    "ni hao ma",
    "hello in chinese",
    "3%2B2%2F(2%2B3)",
    "base64 Hello",
    "SGVsbG8=",
    "&quot;",
    "md5 hello",
    "ecoji Hello",
    "eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxMjMiLCJleHAiOjE3MDAwMDAwMDB9.c2ln",
    "192.168.1.0/24",
    "ip",
    "E_FAIL",
    "LAX",
    "berlin",
    "HRK",
    "IGY",
    "425",
    "US",
    "? color",
    "?"
];

// The index of the query of the demo that is displayed, or -1 if the demo is not active.
// While the demo is active, playing or paused, its buttons are displayed.
var demoIndex = -1;
var demoPlaying = false;

// each query is displayed for this many milliseconds while the demo is playing
var demoDelay = 2500;

function startDemo() {
    historySteps = null;
    demoPlaying = true;
    showDemoTerm(0);
}

function showDemoTerm(index) {
    clearTimeout(demoTimer);
    demoTimer = 0;
    demoIndex = index;
    showQuery(terms[index]);

    if (demoPlaying) {
        demoTimer = setTimeout(function () {
            demoTimer = 0;
            if (demoIndex < terms.length - 1) {
                showDemoTerm(demoIndex + 1);
            } else {
                // the last query stays on the page
                demoPlaying = false;
                updateDemoBar();
            }
        }, demoDelay);
    }

    updateDemoBar();
}

// The demo is paused when the user enters text, clicks a link or goes back. Its buttons are still displayed.
function pauseDemo() {
    clearTimeout(demoTimer);
    demoTimer = 0;
    if (demoPlaying) {
        demoPlaying = false;
        updateDemoBar();
    }
}

// the Play and Pause button
function toggleDemo() {
    if (demoIndex < 0) {
        return;
    }

    if (demoPlaying) {
        pauseDemo();
    } else {
        // Play after the last query starts the demo again
        demoPlaying = true;
        showDemoTerm(demoIndex < terms.length - 1 ? demoIndex : 0);
    }
}

// direction is 1 for the next query and -1 for the previous one
function stepDemo(direction) {
    if (demoIndex < 0) {
        return;
    }

    var index = Math.min(terms.length - 1, Math.max(0, demoIndex + direction));
    showDemoTerm(index);
}

// The Stop button: the demo is not active anymore, and the query that is displayed stays.
function stopDemo() {
    clearTimeout(demoTimer);
    demoTimer = 0;
    demoIndex = -1;
    demoPlaying = false;
    updateDemoBar();
}

function updateDemoBar() {
    var bar = document.getElementById("demoBar");
    if (!bar) {
        return;
    }

    bar.hidden = demoIndex < 0;
    if (demoIndex < 0) {
        return;
    }

    document.getElementById("demoCounter").textContent = (demoIndex + 1) + " / " + terms.length;
    var play = document.getElementById("demoPlay");
    play.textContent = demoPlaying ? "\u23F8\uFE0F" : "\u25B6\uFE0F";
    play.title = demoPlaying ? "Pause" : "Play";
    document.getElementById("demoPrevious").disabled = demoIndex === 0;
    document.getElementById("demoNext").disabled = demoIndex === terms.length - 1;
}

// While the demo is active: Page Down and Page Up for the next and the previous query, Escape to stop.
function onDemoKeyDown(e) {
    if (demoIndex < 0) {
        return;
    }

    if (e.key === "PageDown") {
        stepDemo(1);
    } else if (e.key === "PageUp") {
        stepDemo(-1);
    } else if (e.key === "Escape") {
        stopDemo();
    } else {
        return;
    }

    e.preventDefault();
}

// The stored queries that the Up and Down arrow keys step through, and the place among them.
// The list is read when the first of the keys is pressed, so that it stays the same while
// the keys are used. It is null after the user has entered text or clicked a link.
var historySteps = null;
var historyStepIndex = -1;

// the text of the box before the first arrow key, which the Down key returns to
var historyStepDraft = "";

// direction is 1 for an older query and -1 for a newer one; returns false if there is no stored query
function stepThroughHistory(direction) {
    if (historySteps === null) {
        historySteps = readHistory();
        historyStepDraft = inputBox.value;

        // the query in the box is the latest stored query if it was just entered
        historyStepIndex = historySteps.length > 0 && historySteps[0] === inputBox.value.trim() ? 0 : -1;
    }

    if (historySteps.length === 0) {
        historySteps = null;
        return false;
    }

    var index = historyStepIndex + direction;
    if (index >= -1 && index < historySteps.length) {
        historyStepIndex = index;
        pauseDemo();
        showQuery(index === -1 ? historyStepDraft : historySteps[index]);
        inputBox.setSelectionRange(inputBox.value.length, inputBox.value.length);
    }

    return true;
}

function search(query) {
    clearTimeout(debounceTimer);

    var latest = pendingRequests[lastRequestId];
    if (latest && latest.query === query) {
        // this query is already sent and no other query was sent after it
        return;
    }

    if (!query) {
        showResult(++lastRequestId, "", "");
        return;
    }

    var localResult = getLocalResult(query);
    if (localResult) {
        showResult(++lastRequestId, query, localResult);
        return;
    }

    var url = "api/answers/?query=" + encodeQuery(query);
    var id = ++lastRequestId;
    var request = { query: query, controller: new AbortController() };
    pendingRequests[id] = request;
    updatePendingMark();

    fetch(url, {
        headers: { "Accept": "text/html" },
        signal: request.controller.signal
    }).then(function (response) {
        if (!response.ok) {
            throw new Error("The server returned error " + response.status + ".");
        }

        return response.text();
    }).then(function (html) {
        showResult(id, query, html);
    }, function (error) {
        onRequestFailed(id, query, error);
    });
}

function showResult(id, query, html) {
    if (id < displayedRequestId) {
        return;
    }

    displayedRequestId = id;

    // the answers to the requests that were sent before this one are not needed anymore
    for (var key in pendingRequests) {
        var pendingId = Number(key);
        if (pendingId <= id) {
            var request = pendingRequests[key];
            delete pendingRequests[key];
            if (pendingId < id) {
                request.controller.abort();
            }
        }
    }

    displayResults(html);
    updateUrl(query);
    updatePendingMark();

    historyShown = false;
    clearTimeout(historyTimer);
    historyTimer = 0;
    // a query of the demo is not a query of the user
    var isDemoQuery = demoIndex >= 0 && query === terms[demoIndex];
    if (query && !isDemoQuery) {
        historyTimer = setTimeout(function () {
            historyTimer = 0;

            // the text of the box is another one if the user typed on and the next result is not there yet
            if (inputBox.value.trim() === query.trim()) {
                addToHistory(query, false);
            }
        }, historyDelay);
    }
}

function readHistory() {
    try {
        var list = JSON.parse(localStorage.getItem(historyKey));
        if (Array.isArray(list)) {
            return list.filter(function (item) {
                return typeof item === "string" && item;
            }).slice(0, maxHistoryLength);
        }
    } catch (err) {
        // the browser does not let the page use the storage, or the stored text is not a list
    }

    return [];
}

function writeHistory(list) {
    try {
        localStorage.setItem(historyKey, JSON.stringify(list));
    } catch (err) {
        // the browser does not let the page use the storage, or the storage is full
    }
}

// isEntered is true for a query that was entered with the Enter key, clicked, pasted or
// opened by its address, and false for a query that was typed and then left in the box.
function addToHistory(query, isEntered) {
    query = query.trim();

    // A JSON Web Token gives access to an account, as other secrets do, and it is not stored.
    if (!query || getSecretKind(query)) {
        return;
    }

    var list = readHistory();

    // "26.2 miles in km" replaces "26.2 miles", which was added when the typing stopped for a while
    if (typedHistoryEntry !== null &&
        list[0] === typedHistoryEntry &&
        query !== typedHistoryEntry &&
        query.indexOf(typedHistoryEntry) === 0) {
        list.shift();
    }

    // a query that is in the list already is moved to the start of the list
    list = list.filter(function (item) {
        return item !== query;
    });
    list.unshift(query);
    list = list.slice(0, maxHistoryLength);

    typedHistoryEntry = isEntered ? null : query;
    writeHistory(list);
}

function showHistory() {
    pauseDemo();
    showResult(++lastRequestId, "", getHistoryHtml());
    historyShown = true;
}

function removeFromHistory(query) {
    writeHistory(readHistory().filter(function (item) {
        return item !== query;
    }));

    if (typedHistoryEntry === query) {
        typedHistoryEntry = null;
    }

    historySteps = null;
}

function hideHistory() {
    showResult(++lastRequestId, "", "");
}

function getHistoryHtml() {
    var list = readHistory();
    if (list.length === 0) {
        return getNoteHtml("No recent queries. The queries that you enter in this browser are listed here.");
    }

    var container = document.createElement("div");
    container.className = "answersList";

    var header = document.createElement("div");
    header.className = "sectionHeader";
    header.textContent = "Recent queries";
    container.appendChild(header);

    var links = document.createElement("div");
    links.className = "historyList";
    list.forEach(function (query) {
        var item = document.createElement("div");
        item.className = "historyItem";

        var link = document.createElement("a");
        link.className = "historyLink";
        link.href = "?" + encodeQuery(query);
        link.setAttribute("data-query", query);
        link.title = query;
        link.textContent = query;
        item.appendChild(link);

        // removes this query from the list
        var remove = document.createElement("a");
        remove.className = "historyRemove";
        remove.href = "#";
        remove.setAttribute("data-remove", query);
        remove.title = "Remove from the list";
        remove.textContent = "\u00D7";
        item.appendChild(remove);

        links.appendChild(item);
    });
    container.appendChild(links);

    var footer = document.createElement("div");
    footer.className = "historyFooter";
    footer.appendChild(document.createTextNode("The list is stored in this browser only. "));
    var clear = document.createElement("a");
    clear.href = "#";
    clear.setAttribute("data-action", "clearHistory");
    clear.textContent = "Clear the list";
    footer.appendChild(clear);
    container.appendChild(footer);

    return container.outerHTML;
}

// the clicks on the links of the list of queries; the links of an answer of the server have their own handlers
function onOutputClick(e) {
    var link = e.target.closest ? e.target.closest("a") : null;
    if (!link) {
        return;
    }

    if (link.getAttribute("data-action") === "clearHistory") {
        e.preventDefault();
        if (confirm("Delete the list of recent queries?")) {
            writeHistory([]);
            typedHistoryEntry = null;
            showHistory();
        }

        return;
    }

    if (link.hasAttribute("data-remove")) {
        e.preventDefault();
        removeFromHistory(link.getAttribute("data-remove"));
        showHistory();
        return;
    }

    // a click with Ctrl or Shift opens the address of the link in a new tab or window
    if (link.hasAttribute("data-query") && !e.ctrlKey && !e.metaKey && !e.shiftKey && !e.altKey) {
        e.preventDefault();
        searchFor(link.getAttribute("data-query"));
    }
}

// While a request is not answered, the result on the page belongs to an earlier query.
function updatePendingMark() {
    var container = document.getElementById("outputDiv");
    if (Object.keys(pendingRequests).length === 0) {
        clearTimeout(pendingTimer);
        pendingTimer = 0;
        container.classList.remove("pending");
    } else if (!pendingTimer) {
        pendingTimer = setTimeout(function () {
            container.classList.add("pending");
        }, pendingDelay);
    }
}

function onRequestFailed(id, query, error) {
    if (!pendingRequests[id]) {
        // the request was cancelled because a later result is displayed
        return;
    }

    if (id < lastRequestId) {
        // a later request is not answered yet, and its result or its failure will be displayed
        delete pendingRequests[id];
        updatePendingMark();
        return;
    }

    // fetch reports a failed connection as a TypeError
    var message = error instanceof TypeError ? "The server cannot be reached." : error.message;
    showResult(id, query, getNoteHtml(message));
}

// Returns the HTML of the result of a query that the page answers itself, or null for a
// query that is sent to the server. Passwords are generated here and JSON Web Tokens are
// decoded here, so that they are not sent over the network; Password.cs and Jwt.cs answer
// the same queries for the API. A query that looks like another secret is not sent either.
function getLocalResult(query) {
    return getPasswordsHtml(query) || getSecretHtml(query);
}

// a query that is a JSON Web Token and nothing else: header.payload.signature
var tokenPattern = /^\s*(?:Bearer\s+)?(eyJ[\w-]+)\.([\w-]+)\.[\w-]*\s*$/i;

// A simple check for a secret that was pasted into the box by mistake: the name of the
// kind of secret, and the usual form of its text. The list is short and not complete.
var secretPatterns = [
    // the header and the payload are JSON objects, and the Base64 text of {" is eyJ
    ["JSON Web Token", /(?:^|[^\w-])eyJ[\w-]{8,}\.eyJ[\w-]{8,}\./],
    ["private key", /-----BEGIN [A-Z ]*PRIVATE KEY/],
    ["GitHub token", /\b(?:gh[pousr]_[A-Za-z0-9]{20,}|github_pat_\w{20,})/],
    ["GitLab token", /\bglpat-[\w-]{16,}/],
    ["Slack token", /\bxox[abeprs]-[\w-]{10,}/],
    ["AWS access key", /\b(?:AKIA|ASIA)[0-9A-Z]{16}\b/],
    ["Google API key", /\bAIza[\w-]{35}/],
    ["API key", /\b(?:sk|rk)_(?:live|test)_\w{16,}|\bsk-[\w-]{20,}/],
    ["npm token", /\bnpm_[A-Za-z0-9]{30,}/],
    ["bearer token", /^\s*(?:Authorization:\s*)?Bearer\s+\S{16,}\s*$/i],
    // "Server=db;User Id=sa;Password=..." and "AccountName=...;AccountKey=..."
    ["connection string with a password", /(?:^|;)\s*(?:password|pwd|accountkey|sharedaccesskey)\s*=\s*[^;\s]/i],
    // "https://user:password@host"
    ["address with a password", /\b[a-z][a-z0-9+.-]*:\/\/[^\/\s:@]+:[^\/\s:@]+@\S/i]
];

// Returns the name of the kind of secret that the query looks like, or null. Such a query
// is not sent to the server, not stored in the list of queries and not written into the address.
function getSecretKind(query) {
    if (tokenPattern.test(query)) {
        return "JSON Web Token";
    }

    for (var i = 0; i < secretPatterns.length; i++) {
        if (secretPatterns[i][1].test(query)) {
            return secretPatterns[i][0];
        }
    }

    return null;
}

function getSecretHtml(query) {
    var kind = getSecretKind(query);
    if (!kind) {
        return null;
    }

    var token = tokenPattern.exec(query);
    var html = token ? getTokenHtml(token[1], token[2]) : null;
    return html || getNoteHtml("This text looks like a secret (" + kind + "). It was not sent to the server.");
}

// Returns the JSON object of the header or of the payload of a JSON Web Token,
// or null if the text is not the Base64 form of a JSON object.
function decodeTokenPart(part) {
    try {
        // the letters - and _ of the Base64 form for addresses are + and / for atob
        var base64 = part.replace(/-/g, "+").replace(/_/g, "/");
        while (base64.length % 4 !== 0) {
            base64 += "=";
        }

        var binary = atob(base64);
        var bytes = new Uint8Array(binary.length);
        for (var i = 0; i < binary.length; i++) {
            bytes[i] = binary.charCodeAt(i);
        }

        var value = JSON.parse(new TextDecoder("utf-8", { fatal: true }).decode(bytes));
        return value !== null && typeof value === "object" && !Array.isArray(value) ? value : null;
    } catch (err) {
        return null;
    }
}

// The header and the payload of a JSON Web Token, as Jwt.cs displays them.
// Returns null if one of the two cannot be read.
function getTokenHtml(headerPart, payloadPart) {
    var header = decodeTokenPart(headerPart);
    var payload = decodeTokenPart(payloadPart);
    if (!header || !payload) {
        return null;
    }

    var list = document.createElement("div");
    list.className = "answersList";
    var answer = document.createElement("div");
    list.appendChild(answer);

    [["Header", header], ["Payload", payload]].forEach(function (section) {
        var title = document.createElement("div");
        title.className = "sectionHeader";
        title.textContent = section[0];
        answer.appendChild(title);

        var json = document.createElement("div");
        json.className = "fixed preformatted";
        json.textContent = JSON.stringify(section[1], null, 2);
        answer.appendChild(json);
    });

    // the claims whose value is a time in seconds since 1970
    var table = document.createElement("table");
    [["iat", "Issued at:"], ["nbf", "Not valid before:"], ["exp", "Expires:"]].forEach(function (claim) {
        var seconds = payload[claim[0]];
        if (typeof seconds !== "number" || !(seconds >= -62135596800 && seconds <= 253402300799)) {
            return;
        }

        var milliseconds = Math.round(seconds * 1000);
        var text = new Date(milliseconds).toISOString().slice(0, 19) + "Z";
        if (claim[0] === "exp") {
            text += milliseconds <= Date.now() ? " (expired)" : " (not expired)";
        }

        var tr = table.insertRow();
        var label = tr.insertCell();
        label.className = "gray";
        label.textContent = claim[1];
        var value = tr.insertCell();
        value.className = "fixed";
        value.style.fontSize = "larger";
        value.textContent = text;
    });

    if (table.rows.length > 0) {
        answer.appendChild(table);
    }

    var signature = document.createElement("span");
    signature.className = "gray";
    signature.textContent = "The signature is not verified.";
    answer.appendChild(signature);

    var note = document.createElement("div");
    note.className = "gray";
    note.style.marginTop = "10px";
    note.textContent = "Decoded in this browser. The token is not sent to the server.";
    list.appendChild(note);

    return list.outerHTML;
}

function getPasswordsHtml(query) {
    var match = /^(?:password|passwd|pwd|random password)(?:\s+(\d{1,3}))?$/i.exec(query.trim());
    if (!match || !window.crypto || !crypto.getRandomValues) {
        return null;
    }

    var length = match[1] ? Number(match[1]) : 20;
    if (length < 4 || length > 128) {
        return null;
    }

    var lower = "abcdefghijklmnopqrstuvwxyz";
    var upper = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
    var digits = "0123456789";
    var symbols = "!@#$%^&*-_=+?";

    var rows = [
        ["Letters, digits and symbols:", generatePassword(length, [lower, upper, digits, symbols])],
        ["Letters and digits:", generatePassword(length, [lower, upper, digits])],
        ["Lower-case letters and digits:", generatePassword(length, [lower, digits])]
    ];

    var list = document.createElement("div");
    list.className = "answersList";

    var table = document.createElement("table");
    rows.forEach(function (row) {
        var tr = table.insertRow();
        var label = tr.insertCell();
        label.className = "gray";
        label.textContent = row[0];
        var value = tr.insertCell();
        value.className = "fixed";
        value.style.fontSize = "larger";
        value.textContent = row[1];
    });
    list.appendChild(table);

    var note = document.createElement("div");
    note.className = "gray";
    note.style.marginTop = "10px";
    note.textContent = "Generated in this browser. The passwords are not sent to the server.";
    list.appendChild(note);

    return list.outerHTML;
}

// a random text of characters from the given sets, with at least one character of each set
function generatePassword(length, characterSets) {
    var all = characterSets.join("");
    while (true) {
        var password = "";
        for (var i = 0; i < length; i++) {
            password += all.charAt(getRandomNumber(all.length));
        }

        var hasEachSet = characterSets.every(function (set) {
            for (var j = 0; j < password.length; j++) {
                if (set.indexOf(password.charAt(j)) !== -1) {
                    return true;
                }
            }

            return false;
        });

        if (hasEachSet) {
            return password;
        }
    }
}

// A random number from 0 to count - 1, each with the same probability. A random 32-bit
// number modulo count favours the low remainders, so the numbers above the largest
// multiple of count are not used.
function getRandomNumber(count) {
    var limit = 4294967296 - 4294967296 % count;
    var values = new Uint32Array(1);
    while (true) {
        crypto.getRandomValues(values);
        if (values[0] < limit) {
            return values[0] % count;
        }
    }
}

function getNoteHtml(text) {
    var note = document.createElement("div");
    note.className = "note";
    note.textContent = text;
    return note.outerHTML;
}

function displayResults(data) {
    var container = document.getElementById("outputDiv");
    if (container) {
        if (container.innerHTML !== data) {
            container.innerHTML = data;
        }
    }
}

function onPopState() {
    // The query of an earlier address is displayed again. It is added to the list of
    // queries only if it stays on the page (see historyDelay), and not at once.
    pauseDemo();
    historySteps = null;
    showQuery(getQueryFromUrl());
}

// query is the query whose result is displayed; the text in the input box can be newer
function updateUrl(query) {
    if (query && !getSecretKind(query)) {
        // The decoded texts are compared: the browser encodes an apostrophe
        // in the address and encodeURIComponent does not.
        if (getQueryFromUrl() !== query) {
            top.history.pushState(null, top.document.title, "?" + encodeQuery(query));
        }
    } else if (getSecretKind(getQueryFromUrl())) {
        // A secret is not written into the address. If the page was opened
        // with a secret in its address, the secret is removed from the address.
        top.history.replaceState(null, top.document.title, "/");
    } else {
        if (top.location.pathname !== "/" || top.location.search) {
            top.history.pushState(null, top.document.title, "/");
        }
    }
}

function onWindowResize() {
    updateInputBoxWidth();
}

function updateInputBoxWidth() {

    var pageWidth = window.innerWidth || document.body.clientWidth;
    var pasteButtonWidth = pasteButton.scrollWidth + 25;

    var minInputBoxWidth = 400;

    if (pageWidth < minInputBoxWidth + pasteButtonWidth) {
        inputBox.style.width = `calc(100% - ${pasteButtonWidth}px)`;
        return;
    }

    var length = inputBox.value.length;
    if (length > 15) {
        inputBox.style.width = `calc(100% - ${pasteButtonWidth}px)`;
    }
    else {
        inputBox.style.width = `${minInputBoxWidth}px`;
    }
}
