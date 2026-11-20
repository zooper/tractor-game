const fs = require('fs');
const src = fs.readFileSync('index.html', 'utf8').split('\n');
// the top-level data and the village generator (lines 348..572) run as they are
const code = src.slice(347, 572).join('\n');
const out = new Function(code + '\nreturn { paulus: OSM_PAULUS_HOOK, shops: OSM_SHOPS, water: OSM_WATER, village: villageData() };')();
const dir = 'unity/Assets/StreamingAssets/data/';
fs.writeFileSync(dir + 'paulus_hook.json', JSON.stringify({ map: out.paulus, shops: out.shops, water: out.water }));
fs.writeFileSync(dir + 'kvarnby.json', JSON.stringify(out.village));
console.log(Object.keys(out.village), fs.statSync(dir + 'kvarnby.json').size, fs.statSync(dir + 'paulus_hook.json').size);
