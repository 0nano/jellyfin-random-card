// Playwright helpers. Playwright is resolved from the global installation when available.
import { createRequire } from 'node:module';
import fs from 'node:fs';
import path from 'node:path';

const require = createRequire(import.meta.url);
export const { chromium, devices } = require('playwright');

export const OUTPUT_DIR = path.join(import.meta.dirname, '..', 'output');
fs.mkdirSync(OUTPUT_DIR, { recursive: true });

/**
 * Opens a browser context logged in on the Jellyfin web client.
 */
export async function openSession(browser, baseUrl, { locale = 'fr-FR', viewport = { width: 1400, height: 900 }, device, user = 'admin', password = 'admin', userAgent } = {}) {
    const context = await browser.newContext(device ? { ...devices[device], locale } : { viewport, locale, ...(userAgent ? { userAgent } : {}) });
    const page = await context.newPage();
    // errors: raised by the Random Card script; allErrors: every uncaught error of the page.
    const errors = [];
    const allErrors = [];
    page.on('pageerror', (error) => {
        allErrors.push(error.message);
        if (/RandomCard/.test(error.stack || '')) {
            errors.push(error.message);
        }
    });
    page.on('console', (message) => {
        if (message.type() === 'error' && /RandomCard/i.test(message.text())) {
            errors.push(message.text());
        }
    });
    await page.goto(`${baseUrl}/web/#/login`);
    await page.waitForSelector('#loginPage', { timeout: 60000 });
    // The login page shows the user list or the manual form, depending on the server and the layout.
    const manual = page.locator('#txtManualName');
    await page.locator('#txtManualName:visible, .btnManual:visible').first().waitFor({ timeout: 60000 });
    if (!(await manual.isVisible())) {
        await page.locator('.btnManual:visible').click();
    }
    await page.fill('#txtManualName', user);
    await page.fill('#txtManualPassword', password);
    await page.click('.manualLoginForm button[type=submit]');
    await page.waitForURL(/#\/home/, { timeout: 60000 });
    return { context, page, errors, allErrors };
}

export async function goHome(page, baseUrl) {
    await page.goto(`${baseUrl}/web/#/home`);
    await page.reload();
    await page.waitForSelector('.verticalSection .itemsContainer', { timeout: 60000 });
}

/** Checks an emby-checkbox like a user does (the input itself is visually hidden by Jellyfin). */
export async function setCheckbox(page, id, checked) {
    if ((await page.isChecked(`#${id}`)) !== checked) {
        await page.click(`label[for="${id}"]`);
    }
    if ((await page.isChecked(`#${id}`)) !== checked) {
        throw new Error(`Cannot set #${id} to ${checked}`);
    }
}

export async function screenshot(page, name) {
    await page.waitForTimeout(400);
    await page.screenshot({ path: path.join(OUTPUT_DIR, `${name}.png`) });
}

/** Waits for the result of a suggestion and returns what the page displays. */
export async function readResult(page) {
    await page.waitForFunction(() => !document.querySelector('.randomCard-loading')
        && (document.querySelector('.randomCard-resultCard') || document.querySelector('.randomCard-message')));
    return page.evaluate(() => {
        const card = document.querySelector('.randomCard-resultCard');
        if (!card) {
            return { message: document.querySelector('.randomCard-message').textContent };
        }
        // Text of a node without the material icon ligatures.
        const text = (node) => Array.from(node.childNodes)
            .filter((child) => !(child.classList && child.classList.contains('material-icons')))
            .map((child) => child.textContent).join('').trim();
        return {
            id: card.getAttribute('data-item-id'),
            title: card.querySelector('.randomCard-resultTitle').textContent,
            meta: Array.from(card.querySelectorAll('.randomCard-resultMeta .mediaInfoItem')).map(text).join(' • '),
            genres: (card.querySelector('.randomCard-resultGenres') || { textContent: '' }).textContent,
            reasons: Array.from(card.querySelectorAll('.randomCard-reason')).map((reason) => {
                const label = reason.querySelector('.label');
                return label ? `${label.textContent} : ${reason.querySelector('.content').textContent}` : reason.textContent;
            })
        };
    });
}

/** Ticks or unticks a genre of the "genres" mode. */
export async function setGenre(page, genre, checked) {
    const id = await page.$$eval('.randomCard-genres input[data-genre]', (inputs, name) =>
        (inputs.find((i) => i.getAttribute('data-genre') === name) || {}).id, genre);
    if (!id) {
        throw new Error(`Genre not found: ${genre}`);
    }
    await setCheckbox(page, id, checked);
}

/** Adds a liked title in the "similar" mode. */
export async function addSeed(page, term, title) {
    await page.fill('#randomCardSearch', term);
    await page.locator('.randomCard-searchResult', { hasText: title }).locator('.cardImageContainer').click();
}
