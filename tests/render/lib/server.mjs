// Starts disposable Jellyfin servers in Docker for the render tests.
import { execFileSync } from 'node:child_process';
import fs from 'node:fs';
import path from 'node:path';
import { Jellyfin } from './jellyfin.mjs';

export const IMAGE = process.env.JELLYFIN_IMAGE || 'jellyfin/jellyfin:12.4';

function docker(...args) {
    return execFileSync('docker', args, { encoding: 'utf8', stdio: ['ignore', 'pipe', 'pipe'] }).trim();
}

/**
 * Generates the fictional media library once (shared by every scenario).
 */
export function prepareMedia(workDir) {
    const mediaDir = path.join(workDir, 'media');
    if (fs.existsSync(path.join(mediaDir, 'movies'))) {
        return mediaDir;
    }
    fs.mkdirSync(mediaDir, { recursive: true });
    const sample = path.join(workDir, 'sample.mkv');
    if (!fs.existsSync(sample)) {
        docker('run', '--rm', '--entrypoint', '/usr/lib/jellyfin-ffmpeg/ffmpeg', '-v', `${workDir}:/out`, IMAGE,
            '-v', 'error', '-y', '-f', 'lavfi', '-i', 'color=c=black:s=320x180:d=2', '-c:v', 'libx264', '-pix_fmt', 'yuv420p', '/out/sample.mkv');
    }
    execFileSync('python3', [path.join(import.meta.dirname, '..', 'generate_media.py'), mediaDir, sample], { stdio: 'inherit' });
    return mediaDir;
}

/**
 * Starts a fresh Jellyfin with the given plugins and returns a bootstrapped API client.
 * @param {object} options
 * @param {string} options.name scenario name
 * @param {number} options.port host port
 * @param {string} options.workDir work directory
 * @param {string} options.mediaDir media directory
 * @param {Record<string, string>} options.plugins folder name -> dll path
 * @param {string[]} [options.dockerArgs] extra `docker run` arguments
 * Without mediaDir the server is only set up (wizard done, no library).
 */
export async function startServer({ name, port, workDir, mediaDir, plugins = {}, dockerArgs = [] }) {
    const root = path.join(workDir, name);
    const container = `random-card-${name}`;
    stopServer(container);
    fs.rmSync(root, { recursive: true, force: true });
    for (const [folder, dll] of Object.entries(plugins)) {
        const target = path.join(root, 'config', 'plugins', folder);
        fs.mkdirSync(target, { recursive: true });
        fs.copyFileSync(dll, path.join(target, path.basename(dll)));
    }
    fs.mkdirSync(path.join(root, 'cache'), { recursive: true });

    fs.mkdirSync(path.join(root, 'config'), { recursive: true });

    docker('run', '-d', '--name', container, '-p', `${port}:8096`,
        '-v', `${path.join(root, 'config')}:/config`,
        '-v', `${path.join(root, 'cache')}:/cache`,
        ...(mediaDir ? ['-v', `${mediaDir}:/media:ro`] : []),
        ...dockerArgs,
        IMAGE);

    const jf = new Jellyfin(`http://localhost:${port}`);
    await jf.waitUntilUp();
    await jf.completeWizard('admin', 'admin');
    const server = {
        jf,
        container,
        baseUrl: jf.baseUrl,
        logs: () => execFileSync('docker', ['logs', container], { encoding: 'utf8', stdio: ['ignore', 'pipe', 'pipe'], maxBuffer: 64 * 1024 * 1024 }),
        exec: (...args) => docker('exec', container, ...args)
    };
    if (!mediaDir) {
        return server;
    }

    await jf.addLibrary('Films', 'movies', '/media/movies');
    await jf.addLibrary('Séries', 'tvshows', '/media/shows');
    await jf.scanAndWait(16, 6);

    // Watch history used by the recommendation tests.
    const liked = await jf.findItem('Les Étoiles Lointaines', 'Movie');
    await jf.markPlayed(liked.Id);
    await jf.markFavorite(liked.Id);
    const station = await jf.findItem('Station Andromède', 'Series');
    const episodes = await jf.episodesOf(station.Id);
    await jf.markPlayed(episodes[0].Id);

    return server;
}

export function stopServer(container) {
    try {
        docker('rm', '-f', container);
    } catch {
        // not running
    }
}
