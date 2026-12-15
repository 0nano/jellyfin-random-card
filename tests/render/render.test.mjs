// Render tests: run the plugin on real Jellyfin 12.4 servers (Docker) and drive the web
// client with Playwright, with and without Home Screen Sections / File Transformation.
//
// Environment:
//   RANDOM_CARD_DLL   plugin assembly (default: Release build output)
//   THIRDPARTY_DIR    output of build-thirdparty.sh (required by the Home Screen Sections scenario)
//   JELLYFIN_IMAGE    docker image (default jellyfin/jellyfin:12.4)
import { after, before, describe, test } from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { prepareMedia, startServer, stopServer } from './lib/server.mjs';
import { addSeed, chromium, goHome, openSession, readResult, screenshot, setCheckbox, setGenre } from './lib/browser.mjs';

const PLUGIN_ID = '4b29818b-39e3-4ba4-828a-cc1e8075f8b4';
const HSS_ID = 'b8298e01-2697-407a-b44d-aa8dc795e850';
const ROOT = path.resolve(import.meta.dirname, '..', '..');
const DLL = process.env.RANDOM_CARD_DLL
    || path.join(ROOT, 'Jellyfin.Plugin.RandomCard', 'bin', 'Release', 'net10.0', 'Jellyfin.Plugin.RandomCard.dll');
const THIRDPARTY = process.env.THIRDPARTY_DIR || '';
const WORK = process.env.RENDER_WORK_DIR || path.join(os.tmpdir(), 'random-card-render');

const GENRES = ['Action', 'Animation', 'Aventure', 'Comédie', 'Crime', 'Documentaire', 'Drame', 'Familial', 'Horreur', 'Romance', 'Science-Fiction', 'Thriller'];
// Titles linked to "Les Étoiles Lointaines" (Science-Fiction / Aventure, Léa Martin, Hugo Bernard,
// Claire Dubois, Nébula Films, espace / exploration).
const LINKED_TO_ETOILES = ['Orbite Silencieuse', 'Le Gardien du Temps', 'Lumière d\'Ailleurs', 'Le Signal', 'Duel au Sommet',
    'Poursuite Nocturne', 'Station Andromède', 'Héros de Poche'];

assert.ok(fs.existsSync(DLL), `Plugin not built: ${DLL} (run dotnet build -c Release)`);
fs.mkdirSync(WORK, { recursive: true });
const MEDIA = prepareMedia(WORK);

let browser;
before(async () => {
    browser = await chromium.launch();
});
after(async () => {
    await browser?.close();
});

async function openRandomPage(page) {
    await page.click('[data-random-card] .randomCard-image, [data-random-card].randomCard-button');
    await page.waitForSelector('.randomCardPage');
}

async function setPluginConfig(jf, changes) {
    const config = await jf.getPluginConfiguration(PLUGIN_ID);
    await jf.updatePluginConfiguration(PLUGIN_ID, { ...config, ...changes });
}

async function waitForCard(page, selector = '[data-random-card]') {
    await page.waitForSelector(selector, { timeout: 30000 });
}

// ---------------------------------------------------------------------------
describe('Jellyfin 12.4 without Home Screen Sections / File Transformation', () => {
    let server;
    let session;

    before(async () => {
        server = await startServer({ name: 'vanilla', port: 8196, workDir: WORK, mediaDir: MEDIA, plugins: { RandomCard: DLL } });
        session = await openSession(browser, server.baseUrl);
    });

    after(async () => {
        await session?.context.close();
        if (server) {
            stopServer(server.container);
        }
    });

    test('the built-in middleware injects the client script in index.html', async () => {
        const html = await (await fetch(`${server.baseUrl}/web/index.html`, { headers: { 'Accept-Encoding': 'gzip, br' } })).text();
        assert.equal(html.match(/data-random-card-script/g)?.length, 1);
        const script = await fetch(`${server.baseUrl}/RandomCard/ClientScript`);
        assert.equal(script.status, 200);
        assert.match(script.headers.get('content-type'), /javascript/);
        assert.match(server.logs(), /File Transformation not installed, using the built-in injection/);
    });

    test('the card is added to "Mes médias" with an image from the server', async () => {
        const { page } = session;
        await goHome(page, server.baseUrl);
        await waitForCard(page);
        const card = await page.evaluate(() => {
            const node = document.querySelector('[data-random-card]');
            const section = node.closest('.verticalSection');
            const container = node.parentElement;
            return {
                section: section.querySelector('.sectionTitle').textContent,
                variant: node.getAttribute('data-random-card'),
                isLast: container.lastElementChild === node,
                siblings: Array.from(container.children).filter((c) => c !== node).map((c) => c.getAttribute('data-type')),
                classes: node.className,
                image: node.querySelector('.randomCard-image').style.backgroundImage,
                title: node.querySelector('.cardText').textContent,
                dice: !!node.querySelector('.randomCard-dice')
            };
        });
        assert.equal(card.section, 'Mes médias');
        assert.equal(card.variant, 'card');
        assert.ok(card.isLast);
        assert.deepEqual(card.siblings, ['CollectionFolder', 'CollectionFolder']);
        assert.match(card.classes, /\bcard\b.*overflowBackdropCard/);
        assert.match(card.image, /Items\/[0-9a-f]{32}\/Images\/Backdrop/);
        assert.equal(card.title, 'Aléatoire');
        assert.ok(card.dice);

        const box = await page.locator('[data-random-card]').boundingBox();
        const library = await page.locator('.section0 .card[data-type="CollectionFolder"]').first().boundingBox();
        assert.equal(Math.round(box.width), Math.round(library.width), 'same size as the library cards');
        assert.equal(Math.round(box.y), Math.round(library.y), 'aligned with the library cards');

        const image = await page.evaluate(() => getComputedStyle(document.querySelector('.randomCard-image')).backgroundImage.match(/url\("(.*)"\)/)[1]);
        assert.equal((await fetch(image)).status, 200);
        await screenshot(page, 'vanilla-home');
    });

    test('the card keeps the size of the library cards with a theme (ElegantFin-like rules)', async () => {
        const { page } = session;
        // Themes such as ElegantFin resize the library cards through their attributes and hide their names.
        await page.addStyleTag({ content: '.overflowBackdropCard[data-type="CollectionFolder"] .cardPadder-overflowBackdrop { padding-bottom: 50%; }'
            + ' .overflowBackdropCard[data-type="CollectionFolder"] .cardText-first { display: none; }' });
        await page.waitForFunction(() => {
            const card = document.querySelector('[data-random-card] .cardScalable').getBoundingClientRect();
            const library = document.querySelector('.section0 .card:not([data-random-card]) .cardScalable').getBoundingClientRect();
            return Math.round(card.height) === Math.round(library.height) && !!document.querySelector('[data-random-card] .randomCard-label');
        }, null, { timeout: 5000 });
        const card = await page.evaluate(() => {
            const node = document.querySelector('[data-random-card]');
            const library = node.parentElement.querySelector('.card:not([data-random-card])');
            return {
                height: Math.round(node.getBoundingClientRect().height) === Math.round(library.getBoundingClientRect().height),
                footerHidden: getComputedStyle(node.querySelector('.cardText')).display === 'none',
                label: node.querySelector('.randomCard-overlay .randomCard-label')?.textContent
            };
        });
        assert.deepEqual(card, { height: true, footerHidden: true, label: 'Aléatoire' });
        await screenshot(page, 'vanilla-home-theme');
        await goHome(page, server.baseUrl);
        await waitForCard(page);
    });

    test('a click on the card opens a Jellyfin page in place of the home page, below the header', async () => {
        const { page } = session;
        await openRandomPage(page);
        await page.waitForSelector('.randomCard-genres input[data-genre]', { state: 'attached' });
        const layout = await page.evaluate(() => {
            const root = document.querySelector('.randomCardPage');
            const title = document.querySelector('.randomCardPage-title').getBoundingClientRect();
            const top = document.elementFromPoint(title.left + 10, title.top + title.height / 2);
            const header = document.querySelector('.MuiAppBar-root') || document.querySelector('.skinHeader');
            return {
                page: root.classList.contains('page') && root.classList.contains('libraryPage') && root.getAttribute('data-role'),
                homeHidden: getComputedStyle(document.querySelector('.homePage')).display === 'none',
                headerVisible: !!header && header.getBoundingClientRect().height > 0 && getComputedStyle(header).visibility !== 'hidden',
                titleVisible: !!top && !!top.closest('.randomCardPage'),
                tabs: Array.from(root.querySelectorAll('.emby-tabs .emby-tab-button')).map((t) => t.textContent),
                activeTab: root.querySelector('.emby-tab-button-active').getAttribute('data-tab'),
                kinds: Array.from(document.querySelectorAll('#randomCardKind option')).map((o) => o.textContent),
                kindLabel: document.querySelector('label.selectLabel[for="randomCardKind"]').textContent,
                genreCheckboxes: document.querySelectorAll('.checkboxList .emby-checkbox-label input.emby-checkbox[data-genre]').length
            };
        });
        assert.deepEqual(layout, {
            page: 'page',
            homeHidden: true,
            headerVisible: true,
            titleVisible: true,
            tabs: ['Par genres', 'Selon mes coups de cœur', 'Pour moi', '100 % aléatoire'],
            activeTab: 'genres',
            kinds: ['Films et séries', 'Films', 'Séries'],
            kindLabel: 'Type de média',
            genreCheckboxes: GENRES.length
        });
        await screenshot(page, 'vanilla-page');
    });

    test('genres mode: the genres come from the library metadata and the result matches them', async () => {
        const { page } = session;
        const genres = await page.$$eval('.randomCard-genres input[data-genre]', (inputs) => inputs.map((c) => c.getAttribute('data-genre')));
        assert.deepEqual(genres, GENRES);

        await setGenre(page, 'Science-Fiction', true);
        await page.click('[data-action="genres"]');
        const first = await readResult(page);
        assert.match(first.genres, /Science-Fiction/);
        assert.ok(first.reasons.some((r) => r.includes('Science-Fiction')));
        await screenshot(page, 'vanilla-genres');

        // "Another one" never proposes the same title twice.
        const seen = new Set([first.id]);
        for (let i = 0; i < 3; i++) {
            await page.click('.randomCard-another');
            const next = await readResult(page);
            assert.match(next.genres, /Science-Fiction/);
            assert.ok(!seen.has(next.id), 'no duplicate');
            seen.add(next.id);
        }
    });

    test('genres mode: several genres with "all genres" and the series filter', async () => {
        const { page } = session;
        await page.selectOption('#randomCardKind', 'Series');
        await page.waitForSelector('input[data-genre="Romance"]', { state: 'detached' });
        const seriesGenres = await page.$$eval('.randomCard-genres input[data-genre]', (inputs) => inputs.map((c) => c.getAttribute('data-genre')));
        assert.ok(!seriesGenres.includes('Romance'), 'only the genres of the series');
        // "Science-Fiction" (selected by the previous test) also exists for the series: unselect it.
        assert.equal(await page.isChecked('input[data-genre="Science-Fiction"]'), true);
        await setGenre(page, 'Science-Fiction', false);
        await setGenre(page, 'Crime', true);
        await setGenre(page, 'Drame', true);
        await setCheckbox(page, 'randomCardMatchAll', true);
        await page.click('[data-action="genres"]');
        const result = await readResult(page);
        assert.equal(result.title, 'Les Enquêtes de Margaux');
        assert.match(result.meta, /^Série/);
        await setCheckbox(page, 'randomCardMatchAll', false);
        await page.selectOption('#randomCardKind', 'All');
    });

    test('similar mode: the suggestion is linked to the liked titles and the link is explained', async () => {
        const { page } = session;
        await page.click('[data-tab="similar"]');
        assert.equal(await page.locator('.randomCard-resultCard').count(), 0, 'the result of another mode is cleared');
        await addSeed(page, 'Étoiles', 'Les Étoiles Lointaines');
        assert.equal(await page.locator('.randomCard-seeds .card.portraitCard.randomCard-seed').count(), 1);
        for (let i = 0; i < 4; i++) {
            await page.click('[data-action="similar"]');
            const result = await readResult(page);
            assert.ok(LINKED_TO_ETOILES.includes(result.title), `${result.title} is linked`);
            assert.ok(result.reasons.some((r) => r.startsWith('En lien avec') && r.includes('Les Étoiles Lointaines')));
        }
        await screenshot(page, 'vanilla-similar');

        // Restricted to series.
        await page.selectOption('#randomCardKind', 'Series');
        await page.click('[data-action="similar"]');
        const series = await readResult(page);
        assert.match(series.meta, /^Série/);
        await page.selectOption('#randomCardKind', 'All');

        // A liked title can be removed with the overlay button of its card.
        await page.hover('.randomCard-seed');
        await page.click('.randomCard-seed .cardOverlayButton');
        assert.equal(await page.locator('.randomCard-seed').count(), 0);
        await addSeed(page, 'Étoiles', 'Les Étoiles Lointaines');
    });

    test('recommended mode: one button for a movie, one for a series, based on the history', async () => {
        const { page, errors } = session;
        await page.click('[data-tab="recommended"]');
        await page.click('[data-action="recommend-movie"]');
        const movie = await readResult(page);
        assert.match(movie.meta, /^Film/);
        assert.notEqual(movie.title, 'Les Étoiles Lointaines', 'watched titles are never recommended');
        assert.ok(movie.reasons.some((r) => r.includes('Les Étoiles Lointaines')), 'linked to the watched movie');
        await screenshot(page, 'vanilla-recommended');

        await page.click('[data-action="recommend-series"]');
        const series = await readResult(page);
        assert.match(series.meta, /^Série/);
        assert.notEqual(series.title, 'Station Andromède', 'started series are never recommended');
        assert.deepEqual(errors, []);
    });

    test('100% random mode, with the "exclude watched" option', async () => {
        const { page } = session;
        await page.click('[data-tab="random"]');
        await page.click('[data-action="random"]');
        const any = await readResult(page);
        assert.ok(any.title);
        await screenshot(page, 'vanilla-random');

        await page.selectOption('#randomCardKind', 'Movie');
        await setCheckbox(page, 'randomCardExcludePlayed', true);
        for (let i = 0; i < 6; i++) {
            await page.click('[data-action="random"]');
            const result = await readResult(page);
            assert.match(result.meta, /^Film/);
            assert.notEqual(result.title, 'Les Étoiles Lointaines');
            assert.ok(!result.meta.includes('Déjà vu'));
        }
        await setCheckbox(page, 'randomCardExcludePlayed', false);
        await page.selectOption('#randomCardKind', 'All');
    });

    test('"Voir la fiche" opens the Jellyfin details page of the suggestion', async () => {
        const { page } = session;
        await page.click('[data-action="random"]');
        const result = await readResult(page);
        await page.click('.randomCard-open');
        await page.waitForURL(new RegExp(`details\\?id=${result.id}`));
        assert.equal(await page.locator('.randomCardPage').count(), 0);
        await page.waitForFunction((title) => document.body.innerText.includes(title), result.title, { timeout: 30000 });
    });

    test('Escape, the back button of the page and the back button of the browser close the page', async () => {
        const { page } = session;
        await goHome(page, server.baseUrl);
        await waitForCard(page);
        const homeVisible = () => page.evaluate(() => getComputedStyle(document.querySelector('.homePage')).display !== 'none');
        for (const close of [() => page.keyboard.press('Escape'), () => page.click('.randomCard-back'), () => page.goBack()]) {
            await openRandomPage(page);
            assert.equal(await homeVisible(), false);
            await close();
            await page.waitForSelector('.randomCardPage', { state: 'detached' });
            assert.match(page.url(), /#\/home/);
            assert.equal(await homeVisible(), true);
            await waitForCard(page);
        }
        // Leaving with the header: the page closes and the new page is displayed alone.
        await openRandomPage(page);
        await page.goto(`${server.baseUrl}/web/#/movies?topParentId=${(await server.jf.findLibrary('Films')).Id}&collectionType=movies`);
        await page.waitForSelector('.randomCardPage', { state: 'detached' });
        await page.goBack();
        await page.waitForSelector('.homePage .section0 .card', { timeout: 30000 });
        assert.equal(await homeVisible(), true);
    });

    test('the card still opens the page after leaving it with the links of the Jellyfin header', async () => {
        const { page } = session;
        await goHome(page, server.baseUrl);
        await waitForCard(page);
        for (let i = 0; i < 2; i++) {
            await openRandomPage(page);
            // The 12.x router navigates with history.pushState: no "hashchange" nor "popstate".
            await page.locator('.MuiAppBar-root').getByText('Films', { exact: true }).first().click();
            await page.waitForURL(/#\/movies/);
            await page.waitForSelector('.randomCardPage', { state: 'detached', timeout: 5000 });
            await page.locator('.MuiAppBar-root a[href="#/"]').first().click();
            await page.waitForURL(/#\/home/);
            await waitForCard(page);
            assert.equal(await page.evaluate(() => getComputedStyle(document.querySelector('.homePage:not(.hide)')).display), 'block');
        }
        await openRandomPage(page);
        assert.ok(await page.isVisible('.randomCardPage-title'));
        await page.keyboard.press('Escape');
        await page.waitForSelector('.randomCardPage', { state: 'detached' });
    });

    test('layout: no empty space above the title, tabs aligned with the content, "all genres" highlighted', async () => {
        const { page } = session;
        await openRandomPage(page);
        await page.waitForSelector('.randomCard-genres input[data-genre]', { state: 'attached' });
        const layout = await page.evaluate(() => {
            const box = (q) => document.querySelector(q).getBoundingClientRect();
            const header = (document.querySelector('.MuiAppBar-root') || document.querySelector('.skinHeader')).getBoundingClientRect();
            const matchAll = document.querySelector('.randomCard-matchAll');
            return {
                gapAboveTitle: Math.round(box('.randomCardPage-title').top - header.bottom),
                tabsLeft: Math.round(box('.randomCard-tabs .emby-tab-button').left),
                contentLeft: Math.round(box('#randomCardKind').left),
                sectionLeft: Math.round(box('.randomCard-panel:not(.hide) .sectionTitle').left),
                matchAllBeforeGenres: !!(matchAll.compareDocumentPosition(document.querySelector('.randomCard-genres')) & Node.DOCUMENT_POSITION_FOLLOWING),
                matchAllHasCheckbox: !!matchAll.querySelector('#randomCardMatchAll'),
                matchAllBorder: parseFloat(getComputedStyle(matchAll).borderLeftWidth) > 1
            };
        });
        assert.ok(layout.gapAboveTitle >= 0 && layout.gapAboveTitle < 40, `gap above the title: ${layout.gapAboveTitle}px`);
        assert.equal(layout.tabsLeft, layout.contentLeft);
        assert.equal(layout.sectionLeft, layout.contentLeft);
        assert.deepEqual([layout.matchAllBeforeGenres, layout.matchAllHasCheckbox, layout.matchAllBorder], [true, true, true]);
        await page.keyboard.press('Escape');
        await page.waitForSelector('.randomCardPage', { state: 'detached' });
    });

    test('settings page: values are loaded, saved and applied (template behaviour)', async () => {
        const { page } = session;
        await page.goto(`${server.baseUrl}/web/#/configurationpage?name=Random%20Card`);
        await page.waitForSelector('#RandomCardConfigPage #LibraryList input[data-library]', { state: 'attached', timeout: 30000 });
        const loaded = await page.evaluate(() => ({
            enableCard: document.querySelector('#EnableCard').checked,
            displayMode: document.querySelector('#DisplayMode').value,
            genreWeight: document.querySelector('#GenreWeight').value,
            libraries: Array.from(document.querySelectorAll('#LibraryList label')).map((l) => l.textContent.trim()),
            genres: document.querySelectorAll('#GenreList input[data-genre]').length
        }));
        assert.equal(loaded.enableCard, true);
        assert.equal(loaded.displayMode, 'TextAndLogo');
        assert.equal(loaded.genreWeight, '3');
        assert.deepEqual(loaded.libraries, ['Films — 16 film(s), 0 série(s)', 'Séries — 0 film(s), 6 série(s)']);
        assert.equal(loaded.genres, GENRES.length);
        await screenshot(page, 'vanilla-settings');

        await page.selectOption('#DisplayMode', 'Logo');
        await page.selectOption('#Position', 'First');
        await page.fill('#CardText', 'Hasard');
        // Click the labels, like a user (emby-checkbox inputs are visually hidden).
        await page.locator('label:has(#EnableRandomMode)').click();
        await page.locator('#GenreList label:has(input[data-genre="Action"])').click();
        await page.locator('#GenreList label:has(input[data-genre="Drame"])').click();
        assert.equal(await page.isChecked('#EnableRandomMode'), false);
        await page.click('#RandomCardConfigForm button[type=submit]');
        await page.waitForFunction(() => !document.querySelector('.docspinner, .mdlSpinner'), null, { timeout: 10000 }).catch(() => {});
        await page.waitForTimeout(1500);

        const saved = await server.jf.getPluginConfiguration(PLUGIN_ID);
        assert.equal(saved.DisplayMode, 'Logo');
        assert.equal(saved.Position, 'First');
        assert.equal(saved.CardText, 'Hasard');
        assert.equal(saved.EnableRandomMode, false);
        assert.deepEqual(saved.EnabledGenres, ['Action', 'Drame']);

        // The settings are applied to the card and to the page.
        await goHome(page, server.baseUrl);
        await waitForCard(page);
        const card = await page.evaluate(() => {
            const node = document.querySelector('[data-random-card]');
            return {
                first: node.parentElement.firstElementChild === node,
                title: node.querySelector('.cardText').textContent.trim(),
                dice: !!node.querySelector('.randomCard-dice'),
                label: node.querySelector('.randomCard-image').getAttribute('title')
            };
        });
        assert.deepEqual(card, { first: true, title: '', dice: true, label: 'Hasard' });
        await screenshot(page, 'vanilla-home-logo-first');
        await openRandomPage(page);
        await page.waitForSelector('.randomCard-genres input[data-genre]', { state: 'attached' });
        assert.equal(await page.locator('[data-tab="random"]').count(), 0);
        assert.deepEqual(await page.$$eval('.randomCard-genres input[data-genre]', (c) => c.map((x) => x.getAttribute('data-genre'))), ['Action', 'Drame']);
        await page.keyboard.press('Escape');
    });

    test('text only display, and a card that can be disabled', async () => {
        const { page } = session;
        await setPluginConfig(server.jf, { DisplayMode: 'Text', Position: 'Last', CardText: '', EnableRandomMode: true, EnabledGenres: [] });
        await goHome(page, server.baseUrl);
        await waitForCard(page);
        const card = await page.evaluate(() => {
            const node = document.querySelector('[data-random-card]');
            return { title: node.querySelector('.cardText').textContent, dice: !!node.querySelector('.randomCard-dice') };
        });
        assert.deepEqual(card, { title: 'Aléatoire', dice: false });
        await screenshot(page, 'vanilla-home-text');

        await setPluginConfig(server.jf, { EnableCard: false });
        await goHome(page, server.baseUrl);
        await page.waitForSelector('.section0 .card[data-type="CollectionFolder"]');
        await page.waitForTimeout(2500);
        assert.equal(await page.locator('[data-random-card]').count(), 0);
        await setPluginConfig(server.jf, { EnableCard: true, DisplayMode: 'TextAndLogo' });
    });

    test('logo of the media displayed on the card (LogoSource = MediaLogo)', async () => {
        const { page } = session;
        await setPluginConfig(server.jf, { LogoSource: 'MediaLogo', ImageSource: 'Series' });
        // Only some medias have a logo: reload (new random media) until the card shows one.
        let found = false;
        for (let i = 0; i < 10 && !found; i++) {
            await goHome(page, server.baseUrl);
            await waitForCard(page);
            found = await page.locator('[data-random-card] .randomCard-mediaLogo').count() > 0;
        }
        const image = await page.evaluate(() => document.querySelector('[data-random-card] .randomCard-image').style.backgroundImage);
        assert.match(image, /Images\/Backdrop/);
        if (found) {
            await screenshot(page, 'vanilla-home-media-logo');
        }
        await setPluginConfig(server.jf, { LogoSource: 'Dice', ImageSource: 'MoviesAndSeries' });
    });

    test('"library buttons" home layout: the card becomes a library button', async () => {
        const url = `/DisplayPreferences/usersettings?userId=${server.jf.userId}&client=emby`;
        const prefs = await server.jf.get(url);
        prefs.CustomPrefs = { ...(prefs.CustomPrefs || {}), homesection0: 'librarybuttons' };
        await server.jf.post(url, prefs);
        // The web client keeps the display preferences of a session: use a new one.
        const buttons = await openSession(browser, server.baseUrl);
        try {
            const { page } = buttons;
            await waitForCard(page, '.homeLibraryButtonContainer [data-random-card="button"]');
            const button = await page.evaluate(() => {
                const node = document.querySelector('[data-random-card="button"]');
                const card = node.getBoundingClientRect();
                const library = node.parentElement.querySelector('.homeLibraryButton:not([data-random-card])').getBoundingClientRect();
                return {
                    text: node.querySelector('.homeLibraryText').textContent,
                    siblings: node.parentElement.querySelectorAll('.homeLibraryButton').length,
                    sameHeight: Math.round(card.height) === Math.round(library.height),
                    sameTop: Math.round(card.top) === Math.round(library.top)
                };
            });
            assert.deepEqual(button, { text: 'Aléatoire', siblings: 3, sameHeight: true, sameTop: true });
            await screenshot(page, 'vanilla-home-library-buttons');
            await openRandomPage(page);
            await page.keyboard.press('Escape');
            assert.deepEqual(buttons.errors, []);
        } finally {
            await buttons.context.close();
            delete prefs.CustomPrefs.homesection0;
            await server.jf.post(url, prefs);
        }
    });

    test('english users get english texts', async () => {
        const english = await openSession(browser, server.baseUrl, { locale: 'en-US' });
        try {
            await waitForCard(english.page);
            assert.match(await english.page.locator('[data-random-card]').textContent(), /Random/);
            await openRandomPage(english.page);
            assert.equal(await english.page.locator('.randomCardPage-title').textContent(), 'Find a random media');
            assert.deepEqual(await english.page.$$eval('.randomCard-tab', (tabs) => tabs.map((t) => t.textContent)),
                ['By genres', 'Titles I liked', 'For me', '100% random']);
            await screenshot(english.page, 'vanilla-page-english');
        } finally {
            await english.context.close();
        }
    });

    test('mobile layout', async () => {
        const mobile = await openSession(browser, server.baseUrl, { device: 'Pixel 7' });
        try {
            await waitForCard(mobile.page);
            await screenshot(mobile.page, 'vanilla-mobile-home');
            await openRandomPage(mobile.page);
            await mobile.page.click('[data-tab="random"]');
            await mobile.page.click('[data-action="random"]');
            await readResult(mobile.page);
            const overflow = await mobile.page.evaluate(() => document.querySelector('.randomCardPage-content').scrollWidth > window.innerWidth + 1);
            assert.equal(overflow, false, 'no horizontal overflow');
            await screenshot(mobile.page, 'vanilla-mobile-page');
            assert.deepEqual(mobile.errors, []);
        } finally {
            await mobile.context.close();
        }
    });

    test('no script error was raised during the scenario', () => {
        assert.deepEqual(session.errors, []);
    });
});

// ---------------------------------------------------------------------------
const thirdParty = ['FileTransformation', 'HomeScreenSections', 'PluginPages']
    .map((name) => [name, path.join(THIRDPARTY, name, `Jellyfin.Plugin.${name}.dll`)]);
const hasThirdParty = THIRDPARTY && thirdParty.every(([, dll]) => fs.existsSync(dll));

describe('Jellyfin 12.4 with Home Screen Sections + File Transformation + Plugin Pages', { skip: hasThirdParty ? false : 'THIRDPARTY_DIR not set (run build-thirdparty.sh)' }, () => {
    let server;
    let session;

    async function setMyMediaViewMode(viewMode) {
        const config = await server.jf.getPluginConfiguration(HSS_ID);
        config.Enabled = true;
        config.SectionSettings = [
            { SectionId: 'MyMedia', Enabled: true, AllowUserOverride: true, LowerLimit: 1, UpperLimit: 1, OrderIndex: 0, ViewMode: viewMode },
            { SectionId: 'LatestMovies', Enabled: true, AllowUserOverride: true, LowerLimit: 1, UpperLimit: 1, OrderIndex: 1, ViewMode: 'Landscape' }
        ];
        await server.jf.updatePluginConfiguration(HSS_ID, config);
    }

    before(async () => {
        server = await startServer({
            name: 'hss',
            port: 8197,
            workDir: WORK,
            mediaDir: MEDIA,
            plugins: { RandomCard: DLL, ...Object.fromEntries(thirdParty) }
        });
        await setMyMediaViewMode('Landscape');
        session = await openSession(browser, server.baseUrl);
    });

    after(async () => {
        await session?.context.close();
        if (server) {
            stopServer(server.container);
        }
    });

    test('the script is injected through File Transformation, once, next to Home Screen Sections', async () => {
        const logs = server.logs();
        assert.match(logs, /Random Card: client script injection registered with File Transformation/);
        const html = await (await fetch(`${server.baseUrl}/web/index.html`)).text();
        assert.equal(html.match(/data-random-card-script/g)?.length, 1);
        assert.match(html, /HomeScreen\/home-screen-sections\.css/, 'Home Screen Sections transformation still applied');
    });

    test('javascript chunks matched by the "index.html" pattern are left untouched', async () => {
        // File Transformation uses "index.html" as a non anchored regex: chunks such as
        // "session-login-index-html.<hash>.chunk.js" go through the index.html pipeline too.
        const chunks = server.exec('ls', '/jellyfin/jellyfin-web').split('\n').filter((f) => /index.html.*\.js$/.test(f));
        assert.ok(chunks.length > 0);
        for (const chunk of chunks) {
            const js = await (await fetch(`${server.baseUrl}/web/${chunk}`)).text();
            assert.ok(!js.includes('data-random-card'), `${chunk} must not be modified`);
        }
        const { page, errors } = session;
        await page.waitForSelector('.verticalSection.MyMedia', { timeout: 60000 });
        assert.deepEqual(errors.filter((e) => /Unexpected token|Loading chunk/.test(e)), []);
    });

    test('the card is added to the Home Screen Sections "My Media" section', async () => {
        const { page } = session;
        await goHome(page, server.baseUrl);
        await waitForCard(page, '.verticalSection.MyMedia [data-random-card="card"]');
        const card = await page.evaluate(() => {
            const node = document.querySelector('[data-random-card]');
            return {
                title: node.querySelector('.cardText').textContent,
                image: node.querySelector('.randomCard-image').style.backgroundImage,
                libraries: node.parentElement.querySelectorAll('.card:not([data-random-card])').length,
                cards: document.querySelectorAll('[data-random-card]').length
            };
        });
        assert.equal(card.title, 'Aléatoire');
        assert.match(card.image, /Images\/Backdrop/);
        assert.equal(card.libraries, 2);
        assert.equal(card.cards, 1, 'only one card');
        await screenshot(page, 'hss-home');
    });

    test('the page works the same way with Home Screen Sections', async () => {
        const { page } = session;
        await openRandomPage(page);
        await page.click('[data-tab="similar"]');
        await addSeed(page, 'Étoiles', 'Les Étoiles Lointaines');
        await page.click('[data-action="similar"]');
        const result = await readResult(page);
        assert.ok(LINKED_TO_ETOILES.includes(result.title));
        await screenshot(page, 'hss-similar');
        await page.click('[data-tab="recommended"]');
        await page.click('[data-action="recommend-series"]');
        assert.match((await readResult(page)).meta, /^Série/);
        await page.keyboard.press('Escape');
    });

    test('Home Screen Sections "Portrait" view mode: the card takes the shape of the other cards', async () => {
        const { page } = session;
        await setMyMediaViewMode('Portrait');
        await goHome(page, server.baseUrl);
        await waitForCard(page, '.verticalSection.MyMedia [data-random-card="card"]');
        const shape = await page.evaluate(() => {
            const card = document.querySelector('[data-random-card]');
            const library = card.parentElement.querySelector('.card:not([data-random-card])');
            const a = card.getBoundingClientRect();
            const b = library.getBoundingClientRect();
            return { portrait: /overflowPortraitCard/.test(card.className), width: Math.round(a.width) === Math.round(b.width), height: Math.round(a.height) === Math.round(b.height) };
        });
        assert.deepEqual(shape, { portrait: true, width: true, height: true });
        await screenshot(page, 'hss-home-portrait');
        await setMyMediaViewMode('Landscape');
    });

    test('no script error was raised during the scenario', () => {
        assert.deepEqual(session.errors, []);
    });
});
