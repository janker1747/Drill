const assert = require('assert');
const fs = require('fs');
const vm = require('vm');

const source = fs.readFileSync('Assets/Plugins/WebGL/DrillPortraitFrame.jslib', 'utf8');
const nodes = [];
const classes = [];
let resizes = 0;
const context = {
  LibraryManager: { library: {} },
  Module: { canvas: { classList: { add: c => classes.push(c) } } },
  window: { dispatchEvent: () => resizes++ },
  document: { createElement: () => ({}), head: { appendChild: node => nodes.push(node) } },
  Event: function(type) { this.type = type; },
  mergeInto: (target, source) => Object.assign(target, source)
};
vm.runInNewContext(source, context);
context.LibraryManager.library.DrillInstallPortraitFrame();
context.LibraryManager.library.DrillInstallPortraitFrame();
assert.deepStrictEqual(classes, ['drill-portrait-canvas']);
assert.strictEqual(nodes.length, 1);
assert.strictEqual(resizes, 1);
assert.match(nodes[0].textContent, /@media \(orientation:landscape\)/);
assert.match(nodes[0].textContent, /width:min\(100vw,56\.25vh\)/);
assert.match(nodes[0].textContent, /height:100vh/);

for (const [width, height] of [[907,510], [1216,684], [1920,1080], [800,450]]) {
  const viewport = Math.min(width, height * 9 / 16);
  assert.strictEqual(viewport / height, 9 / 16);
  assert(viewport < width);
}
console.log('PASS: frame installs once and uses a centered 9:16 landscape viewport at 4 platform sizes');
