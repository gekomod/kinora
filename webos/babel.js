// Telewizory LG z 2016 r. mają Chromium 38: bez strzałek, let i szablonów napisów.
const babel = require('@babel/core');
module.exports = (code) => babel.transformSync(code, {
  babelrc: false, configFile: false, sourceType: 'script', comments: false,
  presets: [[require.resolve('@babel/preset-env'), { targets: { chrome: '38', safari: '8' }, modules: false }]],
}).code;
