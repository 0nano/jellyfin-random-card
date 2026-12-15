// End-to-end test of the release packaging: a real Jellyfin 12.4 adds the plugin repository
// manifest produced by scripts/release.py, lists its versions and installs the newest one
// from the catalogue, then loads it.
import { after, before, describe, test } from 'node:test';
import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import fs from 'node:fs';
import http from 'node:http';
import os from 'node:os';
import path from 'node:path';
import { startServer, stopServer } from './lib/server.mjs';

const PLUGIN_ID = '4b29818b-39e3-4ba4-828a-cc1e8075f8b4';
const ROOT = path.resolve(import.meta.dirname, '..', '..');
const RELEASE = path.join(ROOT, 'scripts', 'release.py');
const DLL = process.env.RANDOM_CARD_DLL
    || path.join(ROOT, 'Jellyfin.Plugin.RandomCard', 'bin', 'Release', 'net10.0', 'Jellyfin.Plugin.RandomCard.dll');
const WORK = process.env.RENDER_WORK_DIR || path.join(os.tmpdir(), 'random-card-render');
const REPO_PORT = 8299;
const VERSIONS = ['1.0.0', '1.2.0', '1.10.0']; // published out of order on purpose

const sameGuid = (a, b) => a.replace(/-/g, '').toLowerCase() === b.replace(/-/g, '').toLowerCase();
const sleep = (ms) => new Promise((resolve) => setTimeout(resolve, ms));

describe('Installation from the plugin repository manifest', () => {
    const repoDir = path.join(WORK, 'repository');
    let httpServer;
    let server;
    const requests = [];

    before(async () => {
        assert.ok(fs.existsSync(DLL), `Plugin not built: ${DLL}`);
        fs.rmSync(repoDir, { recursive: true, force: true });
        fs.mkdirSync(repoDir, { recursive: true });
        const manifest = path.join(repoDir, 'manifest.json');
        for (const version of VERSIONS) {
            const [zip, checksum] = execFileSync('python3', [RELEASE, 'package', '--version', version, '--dll', DLL,
                '--out', repoDir, '--changelog', `Version ${version}`], { encoding: 'utf8' }).trim().split('\t');
            execFileSync('python3', [RELEASE, 'manifest', '--manifest', manifest, '--version', version, '--checksum', checksum,
                '--source-url', `http://host.docker.internal:${REPO_PORT}/${path.basename(zip)}`, '--changelog', `Version ${version}`]);
        }

        httpServer = http.createServer((req, res) => {
            requests.push(req.url);
            const file = path.join(repoDir, path.basename(new URL(req.url, 'http://x').pathname));
            if (!fs.existsSync(file)) {
                res.writeHead(404).end();
                return;
            }
            res.writeHead(200, { 'Content-Type': file.endsWith('.json') ? 'application/json' : 'application/zip' });
            fs.createReadStream(file).pipe(res);
        });
        await new Promise((resolve) => httpServer.listen(REPO_PORT, '0.0.0.0', resolve));

        server = await startServer({
            name: 'catalog', port: 8198, workDir: WORK,
            dockerArgs: ['--add-host', 'host.docker.internal:host-gateway']
        });
    });

    after(async () => {
        if (server && !process.env.KEEP_SERVERS) {
            stopServer(server.container);
        }
        await new Promise((resolve) => httpServer?.close(resolve) ?? resolve());
    });

    test('manifest lists versions from the newest to the oldest', () => {
        const manifest = JSON.parse(fs.readFileSync(path.join(repoDir, 'manifest.json'), 'utf8'));
        assert.deepEqual(manifest[0].versions.map((v) => v.version), ['1.10.0.0', '1.2.0.0', '1.0.0.0']);
    });

    test('Jellyfin reads the repository and installs the newest version', async () => {
        const { jf } = server;
        const repositoryUrl = `http://host.docker.internal:${REPO_PORT}/manifest.json`;
        await jf.post('/Repositories', [{ Name: 'Random Card (test)', Url: repositoryUrl, Enabled: true }]);

        const packages = await jf.get('/Packages');
        const pkg = packages.find((p) => sameGuid(p.guid, PLUGIN_ID));
        assert.ok(pkg, `plugin not in the catalogue (requests: ${requests.join(', ')}; packages: ${JSON.stringify(packages.filter((p) => p.name === 'Random Card'))};\n`
            + `${server.logs().split('\n').filter((l) => /repositor|manifest|package/i.test(l)).join('\n')})`);
        assert.equal(pkg.name, 'Random Card');
        assert.deepEqual(pkg.versions.map((v) => v.version), ['1.10.0.0', '1.2.0.0', '1.0.0.0']);

        // No version given: Jellyfin picks the newest compatible one.
        await jf.post(`/Packages/Installed/${encodeURIComponent(pkg.name)}?assemblyGuid=${PLUGIN_ID}`
            + `&repositoryUrl=${encodeURIComponent(repositoryUrl)}`);
        const start = Date.now();
        while (!requests.some((url) => url.endsWith('random-card_1.10.0.0.zip'))) {
            assert.ok(Date.now() - start < 60000, `package not downloaded (requests: ${requests.join(', ')})`);
            await sleep(500);
        }
        const installed = path.join(WORK, 'catalog', 'config', 'plugins');
        while (!fs.readdirSync(installed).some((dir) => dir.includes('1.10.0.0'))) {
            assert.ok(Date.now() - start < 60000, `package not extracted: ${fs.readdirSync(installed).join(', ')}`);
            await sleep(500);
        }
    });

    test('the installed plugin loads after a restart and serves its client', async () => {
        const { jf } = server;
        await jf.post('/System/Restart');
        await sleep(5000);
        await jf.waitUntilUp();
        await jf.login('admin', 'admin');
        const plugin = (await jf.get('/Plugins')).find((p) => sameGuid(p.Id, PLUGIN_ID));
        assert.ok(plugin, 'plugin not loaded');
        // /Plugins reports the assembly version (set by the release build); the loader logs the package one.
        assert.match(server.logs(), /Loaded plugin: Random Card 1\.10\.0\.0/);
        assert.equal(plugin.Status, 'Active');

        const script = await fetch(`${server.baseUrl}/RandomCard/ClientScript`);
        assert.equal(script.status, 200);
        const index = await (await fetch(`${server.baseUrl}/web/index.html`)).text();
        assert.match(index, /data-random-card-script/);
    });
});
