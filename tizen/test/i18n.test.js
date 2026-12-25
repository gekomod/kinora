const test = require('node:test');
const assert = require('node:assert');
const fs = require('fs');
const path = require('path');
const { TEXTS } = require('../js/i18n.js');

const dir = path.join(__dirname, '..', 'js');
const source = fs.readdirSync(dir).map((f) => fs.readFileSync(path.join(dir, f), 'utf8')).join('\n');

test('every text has English and German', () => {
  const used = [...source.matchAll(/\bT\('((?:[^'\\]|\\.)*)'/g)].map((m) => m[1].replace(/\\'/g, "'"));
  assert.ok(used.length > 60);
  assert.deepStrictEqual(used.filter((t) => !TEXTS[t]), []);
  for (const [key, row] of Object.entries(TEXTS)) {
    assert.ok(row.length === 2 && row.every(Boolean), key);
    assert.strictEqual(row.every((r) => r.includes('{0}') === key.includes('{0}')), true, key);
  }
});
