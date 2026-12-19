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
            search(inputBox.value);
        }
    };

    inputBox.oninput = function () {
        onSearchChange();
    };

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
    stopDemo();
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
    stopDemo();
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

var currentDemoTerm = 0;
var terms = [
    "color",
    "lightpink",
    "lightpink|",
    "lightpink|peachpuff",
    "RGB(23,145,175)",
    "rgb 23 145 175|rgb 0 191 255",
    "rnd",
    "rnd * 100",
    "2520",
    "3 * (4 + 5)",
    "e^pi|pi^e",
    "0x42a",
    "guid",
    "3.2 7 11 5.5 19.7 0.4",
    "9,1,100,42,0,0,19",
    "ascii",
    "cake",
    "\\U0001F352",
    "F0 9F 8D 87",
    "3%2B2%2F(2%2B3)",
    "167 lb",
    "30 ounces to grams",
    "75 f",
    "26.2 miles",
    "900 ft in yards",
    "60mph",
    "5 gallons in litres",
    "1670 sq.ft",
    "?"
];

function startDemo() {
    stopDemo();
    currentDemoTerm = 0;
    showQuery(terms[0]);
    demoTimer = setTimeout(advanceDemo, 3000);
}

// the demo is stopped when the user enters text, clicks a link or goes back
function stopDemo() {
    clearTimeout(demoTimer);
    demoTimer = 0;
}

function advanceDemo() {
    demoTimer = 0;

    if (currentDemoTerm < terms.length) {
        var term = terms[currentDemoTerm];
        showQuery(term);
        currentDemoTerm++;
        demoTimer = setTimeout(advanceDemo, 2000);
    }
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
// query that is sent to the server. Passwords are generated here, so that a password is
// not sent over the network. Password.cs answers the same queries for the API.
function getLocalResult(query) {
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
    searchFromCurrentUrl();
}

// query is the query whose result is displayed; the text in the input box can be newer
function updateUrl(query) {
    if (query) {
        // The decoded texts are compared: the browser encodes an apostrophe
        // in the address and encodeURIComponent does not.
        if (getQueryFromUrl() !== query) {
            top.history.pushState(null, top.document.title, "?" + encodeQuery(query));
        }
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
