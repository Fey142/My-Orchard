// Optional maintenance tool. Run with Node.js in a directory containing the
// extracted GeoNames cities500.txt, SI.txt, countryInfo.txt and admin1CodesASCII.txt.
// https://download.geonames.org/export/dump/ (CC BY 4.0)
const fs = require("node:fs");
const zlib = require("node:zlib");
function read(file, visit) {
    for (const row of fs.readFileSync(file, "utf8").split(/\r?\n/))
        if (row && !row.startsWith("#")) visit(row.split("\t"));
}
function fold(s) {
    return s.toLowerCase().normalize("NFD").replace(/ß/g, "ss").replace(/ł/g, "l")
        .replace(/đ/g, "d").replace(/ø/g, "o").replace(/[^\p{L}\p{Nd}]/gu, "");
}
const country = new Map(), region = new Map(), places = new Map();
read("countryInfo.txt", f => country.set(f[0], f[4]));
read("admin1CodesASCII.txt", f => region.set(f[0], f[1]));
function add(f) {
    if (f[6] !== "P" || /^(PPLH|PPLQ|PPLW|PPLX|PPLCH|PPLS)$/.test(f[7]) || Math.abs(+f[4]) > 85.05112878) return;
    let admin = region.get(f[8] + "." + f[10]) || "";
    if (f[8] === "SI") admin = admin.replace(/^(City )?Municipality of /, "");
    if (admin === f[1]) admin = "";
    const area = [admin, country.get(f[8]) || f[8]].filter(Boolean).join(", ");
    const keys = new Set([fold(f[1]), fold(f[2])]);
    if (f[7] === "PPLC" || +f[14] >= 100000) {
        for (const alt of f[3].split(",")) {
            if (alt.length >= 4 && alt.length <= 45 && /^[\p{Script=Latin} .'’-]+$/u.test(alt)) keys.add(fold(alt));
        }
    }
    const label = [f[1], area, f[4], f[5]].join("\t");
    places.set(f[0], {keys, label, pop: +f[14]});
}
read("cities500.txt", add);
read("SI.txt", add);
const rows = [];
for (const p of places.values()) {
    let alias = 0;
    for (const key of p.keys) {
        if (key) rows.push([key, alias, p.pop, p.label]);
        alias = 1;
    }
}
rows.sort((a,b) => a[0] < b[0] ? -1 : a[0] > b[0] ? 1 : a[1]-b[1] || b[2]-a[2]);
fs.writeFileSync("places.tsv.gz", zlib.gzipSync(rows.map(r => r.join("\t")).join("\n"), {level: 9}));
console.log(places.size + " places, " + rows.length + " names");
