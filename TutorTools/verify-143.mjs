import {execFileSync} from 'node:child_process';
import {readFileSync} from 'node:fs';
import {createHash} from 'node:crypto';
import {fileURLToPath} from 'node:url';
import assert from 'node:assert/strict';
const root = fileURLToPath(new URL('../', import.meta.url));
const run = script => execFileSync(process.execPath, ['TutorTools/' + script], {cwd:root, stdio:'inherit'});
run('package.mjs');
const name = 'com.tutorstudy.editor-1.43.0.tgz';
const read = dir => readFileSync(new URL(dir + name, import.meta.url));
const archive = read('Releases/');
assert.equal(createHash('sha256').update(archive).digest('hex'), 'a5cd4bb65881523e1dae4f9d50043fcce77851256fce5b79bfe1796a2c36a177');
assert.ok(archive.equals(read('../Library/UnityTutor/')), 'Rebuild differs from v1.43.0');
for (const suite of ['adaptive-teaching','evidence-integrity','project-intelligence','source-index','teaching-guidance'])
    run('test-' + suite + '-offline.mjs');
