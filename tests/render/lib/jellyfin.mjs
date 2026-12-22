// Minimal Jellyfin API client used to bootstrap a fresh server for the render tests.

const CLIENT_HEADER = 'MediaBrowser Client="RandomCardTests", Device="CI", DeviceId="random-card-tests", Version="1.0.0"';

export class Jellyfin {
    constructor(baseUrl) {
        this.baseUrl = baseUrl.replace(/\/$/, '');
        this.token = null;
        this.userId = null;
    }

    authHeader() {
        return this.token ? `${CLIENT_HEADER}, Token="${this.token}"` : CLIENT_HEADER;
    }

    async request(method, path, body, { allowError = false, raw = false } = {}) {
        const response = await fetch(this.baseUrl + path, {
            method,
            headers: {
                Authorization: this.authHeader(),
                ...(body !== undefined ? { 'Content-Type': 'application/json' } : {})
            },
            body: body !== undefined ? JSON.stringify(body) : undefined
        });
        if (!response.ok && !allowError) {
            throw new Error(`${method} ${path} -> ${response.status} ${await response.text()}`);
        }
        if (raw) {
            return response;
        }
        const text = await response.text();
        return text ? JSON.parse(text) : null;
    }

    get(path, options) { return this.request('GET', path, undefined, options); }

    post(path, body, options) { return this.request('POST', path, body, options); }

    async waitUntilUp(timeoutMs = 120000) {
        const start = Date.now();
        while (Date.now() - start < timeoutMs) {
            try {
                const info = await this.get('/System/Info/Public');
                if (info && info.Version) {
                    return info;
                }
            } catch {
                // not ready yet
            }
            await sleep(1000);
        }
        throw new Error('Jellyfin did not start in time');
    }

    async completeWizard(user, password) {
        const info = await this.get('/System/Info/Public');
        if (!info.StartupWizardCompleted) {
            await this.post('/Startup/Configuration', { UICulture: 'fr-FR', MetadataCountryCode: 'FR', PreferredMetadataLanguage: 'fr' });
            await this.get('/Startup/User');
            await this.post('/Startup/User', { Name: user, Password: password });
            await this.post('/Startup/RemoteAccess', { EnableRemoteAccess: true, EnableAutomaticPortMapping: false });
            await this.post('/Startup/Complete');
        }
        await this.login(user, password);
    }

    async login(user, password) {
        const auth = await this.post('/Users/AuthenticateByName', { Username: user, Pw: password });
        this.token = auth.AccessToken;
        this.userId = auth.User.Id;
        return auth;
    }

    async addLibrary(name, collectionType, path) {
        const existing = await this.get('/Library/VirtualFolders');
        if (existing.some((folder) => folder.Name === name)) {
            return;
        }
        const noFetchers = (type) => ({ Type: type, MetadataFetchers: [], ImageFetchers: [], MetadataFetcherOrder: [], ImageFetcherOrder: [] });
        const query = new URLSearchParams({ name, collectionType, paths: path, refreshLibrary: 'false' });
        await this.post(`/Library/VirtualFolders?${query}`, {
            LibraryOptions: {
                EnableRealtimeMonitor: false,
                EnableChapterImageExtraction: false,
                ExtractChapterImagesDuringLibraryScan: false,
                EnableTrickplayImageExtraction: false,
                SaveLocalMetadata: false,
                PathInfos: [{ Path: path }],
                TypeOptions: ['Movie', 'Series', 'Season', 'Episode'].map(noFetchers)
            }
        });
    }

    async scanAndWait(expectedMovies, expectedSeries, timeoutMs = 180000) {
        await this.post('/Library/Refresh');
        const start = Date.now();
        while (Date.now() - start < timeoutMs) {
            const counts = await this.get('/Items/Counts');
            const tasks = await this.get('/ScheduledTasks?isHidden=false');
            const scanning = tasks.some((task) => task.Key === 'RefreshLibrary' && task.State !== 'Idle');
            if (!scanning && counts.MovieCount >= expectedMovies && counts.SeriesCount >= expectedSeries) {
                return counts;
            }
            await sleep(2000);
        }
        throw new Error('Library scan did not finish in time');
    }

    async findLibrary(name) {
        const views = await this.get(`/UserViews?userId=${this.userId}`);
        return views.Items.find((view) => view.Name === name);
    }

    /** Creates a user (not an administrator) and returns its id. */
    async createUser(name, password) {
        const user = await this.post('/Users/New', { Name: name, Password: password });
        return user.Id;
    }

    /** Changes the policy of a user (library access, administrator...). */
    async setUserPolicy(userId, changes) {
        const user = await this.get(`/Users/${userId}`);
        await this.post(`/Users/${userId}/Policy`, { ...user.Policy, ...changes });
    }

    /** Changes the metadata of an item (name, genres...). */
    async updateItem(itemId, changes) {
        const item = await this.get(`/Items/${itemId}?userId=${this.userId}`);
        await this.post(`/Items/${itemId}`, { ...item, ...changes, LockData: true });
    }

    async findItem(name, type) {
        const query = new URLSearchParams({ searchTerm: name, includeItemTypes: type, recursive: 'true', userId: this.userId });
        const result = await this.get(`/Items?${query}`);
        const item = result.Items.find((i) => i.Name === name);
        if (!item) {
            throw new Error(`Item not found: ${name}`);
        }
        return item;
    }

    async markPlayed(itemId) {
        await this.post(`/UserPlayedItems/${itemId}?userId=${this.userId}`);
    }

    async markFavorite(itemId) {
        await this.post(`/UserFavoriteItems/${itemId}?userId=${this.userId}`);
    }

    async episodesOf(seriesId) {
        const result = await this.get(`/Shows/${seriesId}/Episodes?userId=${this.userId}`);
        return result.Items;
    }

    async getPluginConfiguration(pluginId) {
        return this.get(`/Plugins/${pluginId}/Configuration`);
    }

    async updatePluginConfiguration(pluginId, config) {
        await this.post(`/Plugins/${pluginId}/Configuration`, config);
    }

    async plugins() {
        return this.get('/Plugins');
    }
}

export function sleep(ms) {
    return new Promise((resolve) => setTimeout(resolve, ms));
}
