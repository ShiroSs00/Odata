const metrics = {
  Confirmed: { label: "Confirmed", color: "Blues" },
  Active: { label: "Active", color: "YlOrRd" },
  Recovered: { label: "Recovered", color: "Greens" },
  Deaths: { label: "Deaths", color: "Reds" },
  DailyIncrease: { label: "Daily Increase", color: "Purples" }
};

let countries = [];
let currentMetric = "Confirmed";

const formatter = new Intl.NumberFormat("en-US");

async function init() {
  const response = await fetch("/odata/Countries?$orderby=Confirmed desc&$top=5000");
  const payload = await response.json();
  countries = payload.value ?? [];

  renderStats();
  renderTable();
  renderCharts();

  document.querySelectorAll(".metric-button").forEach(button => {
    button.addEventListener("click", () => {
      currentMetric = button.dataset.metric;
      document.querySelectorAll(".metric-button").forEach(item => item.classList.remove("active"));
      button.classList.add("active");
      renderCharts();
    });
  });
}

function renderStats() {
  setText("statConfirmed", total("Confirmed"));
  setText("statActive", total("Active"));
  setText("statRecovered", total("Recovered"));
  setText("statDeaths", total("Deaths"));

  const latest = countries[0]?.LastUpdate;
  setText("lastUpdate", latest ? `Last update: ${new Date(latest).toLocaleDateString()}` : "");
}

function renderTable() {
  const rows = countries.slice(0, 12).map(country => `
    <tr>
      <td>${escapeHtml(country.CountryRegion)}</td>
      <td>${format(country.Confirmed)}</td>
      <td>${format(country.Active)}</td>
      <td>${format(country.Recovered)}</td>
      <td>${format(country.Deaths)}</td>
      <td>${format(country.DailyIncrease)}</td>
    </tr>
  `).join("");

  document.getElementById("countryRows").innerHTML = rows;
}

function renderCharts() {
  const metric = metrics[currentMetric];
  setText("mapTitle", `${metric.label} Cases World Wide`);

  const mapTrace = {
    type: "choropleth",
    locationmode: "country names",
    locations: countries.map(country => normalizeCountryName(country.CountryRegion)),
    z: countries.map(country => country[currentMetric]),
    text: countries.map(country => country.CountryRegion),
    colorscale: metric.color,
    marker: { line: { color: "#8f9aaa", width: 0.5 } },
    colorbar: { title: metric.label, thickness: 14 }
  };

  Plotly.newPlot("map", [mapTrace], {
    margin: { l: 0, r: 0, t: 8, b: 0 },
    geo: {
      projection: { type: "natural earth" },
      showframe: true,
      framecolor: "#bdc9d6",
      showcoastlines: true,
      coastlinecolor: "#8f9aaa",
      bgcolor: "#ffffff",
      landcolor: "#f3f6f9"
    }
  }, { responsive: true, displayModeBar: false });

  const topCountries = countries
    .filter(country => country[currentMetric] > 0)
    .slice(0, 60);

  Plotly.newPlot("treemap", [{
    type: "treemap",
    labels: ["World", ...topCountries.map(country => country.CountryRegion)],
    parents: ["", ...topCountries.map(() => "World")],
    values: [topCountries.reduce((sum, country) => sum + country[currentMetric], 0), ...topCountries.map(country => country[currentMetric])],
    textinfo: "label+value+percent parent",
    branchvalues: "total",
    marker: { line: { width: 1, color: "#ffffff" } },
    hovertemplate: "<b>%{label}</b><br>%{value:,}<br>%{percentParent:.2%}<extra></extra>"
  }], {
    margin: { l: 0, r: 0, t: 8, b: 0 }
  }, { responsive: true, displayModeBar: false });
}

function total(metric) {
  return countries.reduce((sum, country) => sum + Number(country[metric] ?? 0), 0);
}

function setText(id, value) {
  document.getElementById(id).textContent = typeof value === "number" ? format(value) : value;
}

function format(value) {
  return formatter.format(Math.round(Number(value ?? 0)));
}

function normalizeCountryName(name) {
  const aliases = {
    "US": "United States",
    "Korea, South": "South Korea",
    "Taiwan*": "Taiwan",
    "Congo (Kinshasa)": "Democratic Republic of the Congo",
    "Congo (Brazzaville)": "Republic of the Congo",
    "Cote d'Ivoire": "Ivory Coast",
    "Burma": "Myanmar"
  };

  return aliases[name] ?? name;
}

function escapeHtml(value) {
  return String(value)
    .replaceAll("&", "&amp;")
    .replaceAll("<", "&lt;")
    .replaceAll(">", "&gt;")
    .replaceAll('"', "&quot;")
    .replaceAll("'", "&#039;");
}

init().catch(error => {
  document.body.insertAdjacentHTML("afterbegin", `<p class="load-error">${escapeHtml(error.message)}</p>`);
});
