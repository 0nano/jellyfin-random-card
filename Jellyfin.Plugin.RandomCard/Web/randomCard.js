/*
 * Jellyfin Random Card - client script.
 * Adds a "Random" card to the "My Media" section of the home page (vanilla
 * jellyfin-web or Home Screen Sections) and opens a page to find a random
 * movie or series.
 */
(function () {
    'use strict';

    if (window.RandomCard && window.RandomCard.loaded) {
        return;
    }

    var CARD_ATTR = 'data-random-card';
    var IMAGE_CACHE_MS = 30000;
    var SETTINGS_CACHE_MS = 60000;

    var STRINGS = {
        fr: {
            cardText: 'Aléatoire',
            cardAria: 'Trouver un film ou une série au hasard',
            pageTitle: 'Trouver un média au hasard',
            back: 'Retour',
            kindAll: 'Films et séries',
            kindMovie: 'Films',
            kindSeries: 'Séries',
            excludePlayed: 'Exclure les titres déjà vus',
            tabGenres: 'Par genres',
            tabSimilar: 'Selon mes coups de cœur',
            tabRecommended: 'Pour moi',
            tabRandom: '100 % aléatoire',
            genresHelp: 'Choisissez un ou plusieurs genres.',
            matchAllGenres: 'Le titre doit avoir tous les genres choisis',
            noGenres: 'Aucun genre disponible.',
            findGenres: 'Trouver',
            similarHelp: 'Ajoutez des titres que vous avez aimés : la suggestion leur sera liée par les genres, les acteurs, les réalisateurs, les sociétés de production ou les thématiques.',
            searchPlaceholder: 'Rechercher un film ou une série…',
            noSearchResult: 'Aucun résultat.',
            selectedTitles: 'Titres aimés',
            findSimilar: 'Trouver un titre lié',
            recommendedHelp: 'Une suggestion basée sur votre historique de visionnage.',
            recommendMovie: 'Un film pour moi',
            recommendSeries: 'Une série pour moi',
            randomHelp: 'Aucun critère : laissez le hasard décider.',
            randomButton: 'Surprends-moi !',
            loading: 'Recherche…',
            nothingFound: 'Aucun titre ne correspond à ces critères.',
            error: 'Une erreur est survenue.',
            selectGenre: 'Sélectionnez au moins un genre.',
            selectSeed: 'Ajoutez au moins un titre aimé.',
            openDetails: 'Voir la fiche',
            another: 'Un autre',
            movie: 'Film',
            series: 'Série',
            played: 'Déjà vu',
            reasonGenres: 'Genres en commun',
            reasonActors: 'Acteurs',
            reasonDirectors: 'Réalisation',
            reasonStudios: 'Production',
            reasonTags: 'Thématiques',
            reasonLinked: 'En lien avec',
            reasonFallback: 'Aucun lien trouvé : voici un titre au hasard.',
            reasonRandom: 'Tiré au sort parmi {0} titres.',
            remove: 'Retirer'
        },
        en: {
            cardText: 'Random',
            cardAria: 'Find a random movie or series',
            pageTitle: 'Find a random media',
            back: 'Back',
            kindAll: 'Movies and series',
            kindMovie: 'Movies',
            kindSeries: 'Series',
            excludePlayed: 'Exclude already watched titles',
            tabGenres: 'By genres',
            tabSimilar: 'Titles I liked',
            tabRecommended: 'For me',
            tabRandom: '100% random',
            genresHelp: 'Pick one or more genres.',
            matchAllGenres: 'The title must have every selected genre',
            noGenres: 'No genre available.',
            findGenres: 'Find',
            similarHelp: 'Add titles you liked: the suggestion will be linked to them by genres, actors, directors, production companies or themes.',
            searchPlaceholder: 'Search a movie or a series…',
            noSearchResult: 'No result.',
            selectedTitles: 'Liked titles',
            findSimilar: 'Find a linked title',
            recommendedHelp: 'A suggestion based on your watch history.',
            recommendMovie: 'A movie for me',
            recommendSeries: 'A series for me',
            randomHelp: 'No criteria: let chance decide.',
            randomButton: 'Surprise me!',
            loading: 'Searching…',
            nothingFound: 'No title matches these criteria.',
            error: 'An error occurred.',
            selectGenre: 'Select at least one genre.',
            selectSeed: 'Add at least one liked title.',
            openDetails: 'Open details',
            another: 'Another one',
            movie: 'Movie',
            series: 'Series',
            played: 'Watched',
            reasonGenres: 'Shared genres',
            reasonActors: 'Actors',
            reasonDirectors: 'Directed by',
            reasonStudios: 'Production',
            reasonTags: 'Themes',
            reasonLinked: 'Linked to',
            reasonFallback: 'No link found: here is a random title.',
            reasonRandom: 'Drawn among {0} titles.',
            remove: 'Remove'
        }
    };

    var DICE_SVG = '<svg class="randomCard-dice" viewBox="0 0 64 64" aria-hidden="true" focusable="false">'
        + '<rect x="6" y="6" width="52" height="52" rx="12" ry="12" fill="none" stroke="currentColor" stroke-width="4"/>'
        + '<circle cx="20" cy="20" r="5" fill="currentColor"/><circle cx="44" cy="20" r="5" fill="currentColor"/>'
        + '<circle cx="32" cy="32" r="5" fill="currentColor"/><circle cx="20" cy="44" r="5" fill="currentColor"/>'
        + '<circle cx="44" cy="44" r="5" fill="currentColor"/></svg>';

    var state = {
        settings: null,
        settingsAt: 0,
        settingsPromise: null,
        image: null,
        imageAt: 0,
        imagePromise: null,
        scheduled: false,
        page: null
    };

    // ---------------------------------------------------------------- utils

    function language() {
        var lang = (document.documentElement.getAttribute('lang') || navigator.language || 'en').toLowerCase();
        return lang.indexOf('fr') === 0 ? 'fr' : 'en';
    }

    function t(key, arg) {
        var table = STRINGS[language()] || STRINGS.en;
        var value = table[key] || STRINGS.en[key] || key;
        return arg === undefined ? value : value.replace('{0}', String(arg));
    }

    function el(tag, attrs, children) {
        var node = document.createElement(tag);
        if (attrs) {
            Object.keys(attrs).forEach(function (name) {
                var value = attrs[name];
                if (value === undefined || value === null || value === false) {
                    return;
                }
                if (name === 'text') {
                    node.textContent = value;
                } else if (name === 'html') {
                    node.innerHTML = value;
                } else if (name === 'className') {
                    node.className = value;
                } else if (name.indexOf('on') === 0 && typeof value === 'function') {
                    node.addEventListener(name.substring(2), value);
                } else {
                    node.setAttribute(name, value === true ? '' : value);
                }
            });
        }
        (children || []).forEach(function (child) {
            if (child === null || child === undefined) {
                return;
            }
            node.appendChild(typeof child === 'string' ? document.createTextNode(child) : child);
        });
        return node;
    }

    function getApiClient() {
        var client = window.ApiClient;
        if (!client || typeof client.getUrl !== 'function' || typeof client.accessToken !== 'function') {
            return null;
        }
        if (!client.accessToken() || !client.getCurrentUserId()) {
            return null;
        }
        return client;
    }

    function request(method, path, query, body) {
        var client = getApiClient();
        if (!client) {
            return Promise.reject(new Error('Not logged in'));
        }
        var headers = {
            'Accept': 'application/json',
            'Authorization': 'MediaBrowser Token="' + client.accessToken() + '"'
        };
        if (body !== undefined) {
            headers['Content-Type'] = 'application/json';
        }
        return fetch(client.getUrl(path, query || {}), {
            method: method,
            headers: headers,
            body: body === undefined ? undefined : JSON.stringify(body)
        }).then(function (response) {
            if (response.status === 204) {
                return null;
            }
            if (!response.ok) {
                var error = new Error('HTTP ' + response.status);
                error.status = response.status;
                throw error;
            }
            return response.json();
        });
    }

    function imageUrl(itemId, type, maxWidth) {
        var client = getApiClient();
        return client ? client.getUrl('Items/' + itemId + '/Images/' + type, { maxWidth: maxWidth, quality: 90 }) : '';
    }

    function ensureStyle() {
        if (document.getElementById('randomCardStyle')) {
            return;
        }
        var client = getApiClient();
        var href = client ? client.getUrl('RandomCard/ClientStyle') : '../RandomCard/ClientStyle';
        document.head.appendChild(el('link', { id: 'randomCardStyle', rel: 'stylesheet', type: 'text/css', href: href }));
    }

    // ------------------------------------------------------------- settings

    function loadSettings() {
        var now = Date.now();
        if (state.settings && now - state.settingsAt < SETTINGS_CACHE_MS) {
            return Promise.resolve(state.settings);
        }
        if (!state.settingsPromise) {
            state.settingsPromise = request('GET', 'RandomCard/Settings').then(function (settings) {
                state.settings = settings;
                state.settingsAt = Date.now();
                state.settingsPromise = null;
                return settings;
            }, function (err) {
                state.settingsPromise = null;
                throw err;
            });
        }
        return state.settingsPromise;
    }

    function loadCardImage() {
        var now = Date.now();
        if (state.imageAt && now - state.imageAt < IMAGE_CACHE_MS) {
            return Promise.resolve(state.image);
        }
        if (!state.imagePromise) {
            state.imagePromise = request('GET', 'RandomCard/CardImage').then(function (image) {
                state.image = image;
                state.imageAt = Date.now();
                state.imagePromise = null;
                return image;
            }, function () {
                state.imagePromise = null;
                return null;
            });
        }
        return state.imagePromise;
    }

    // ------------------------------------------------------ my media lookup

    function isLibraryCard(card) {
        var type = card.getAttribute('data-type');
        return type === 'CollectionFolder' || type === 'UserView' || card.hasAttribute('data-collectiontype');
    }

    /**
     * Finds the containers of the "My Media" section(s):
     * - Home Screen Sections: .verticalSection.MyMedia .itemsContainer
     * - vanilla "small library tiles": .homeLibraryButtonContainer
     * - vanilla "library tiles": .itemsContainer holding library cards.
     */
    function findMyMediaContainers(root) {
        var scope = root || document;
        var found = [];
        function add(container) {
            if (container && found.indexOf(container) === -1) {
                found.push(container);
            }
        }

        Array.prototype.forEach.call(scope.querySelectorAll('.verticalSection.MyMedia .itemsContainer'), add);
        Array.prototype.forEach.call(scope.querySelectorAll('.homeLibraryButtonContainer'), add);
        Array.prototype.forEach.call(scope.querySelectorAll('.itemsContainer'), function (container) {
            if (found.indexOf(container) !== -1) {
                return;
            }
            if (container.querySelector(':scope > .homeLibraryButton')) {
                add(container);
                return;
            }
            var cards = container.querySelectorAll(':scope > .card');
            if (cards.length && Array.prototype.every.call(cards, function (card) {
                return card.hasAttribute(CARD_ATTR) || isLibraryCard(card);
            }) && Array.prototype.some.call(cards, isLibraryCard)) {
                add(container);
            }
        });

        return found.filter(function (container) {
            // Only the home page: vanilla home tab or Home Screen Sections.
            return !!container.closest('.homePage, #homeTab, .homeSectionsContainer, .sections, [data-page]');
        });
    }

    // ----------------------------------------------------------- card build

    function cardLabel(settings) {
        return (settings && settings.CardText) ? settings.CardText : t('cardText');
    }

    function showsText(settings) {
        return settings.DisplayMode !== 'Logo';
    }

    function showsLogo(settings) {
        return settings.DisplayMode !== 'Text';
    }

    function logoNode(settings, image) {
        if (settings.LogoSource === 'MediaLogo' && image && image.HasLogo) {
            return el('img', {
                className: 'randomCard-mediaLogo',
                src: imageUrl(image.ItemId, 'Logo', 400),
                alt: '',
                draggable: 'false'
            });
        }
        return el('span', { className: 'randomCard-logo', html: DICE_SVG });
    }

    function onCardClick(e) {
        e.preventDefault();
        e.stopPropagation();
        openPage();
    }

    function buildButtonCard(settings, image) {
        var label = cardLabel(settings);
        var children = [];
        if (showsLogo(settings)) {
            var logo = logoNode(settings, image);
            logo.classList.add('homeLibraryIcon');
            children.push(logo);
        }
        if (showsText(settings)) {
            children.push(el('span', { className: 'homeLibraryText', text: label }));
        }
        var button = el('a', {
            href: '#',
            className: 'raised homeLibraryButton emby-button randomCard randomCard-button',
            'aria-label': t('cardAria'),
            title: label,
            onclick: onCardClick
        }, children);
        button.setAttribute(CARD_ATTR, 'button');
        if (image) {
            button.style.backgroundImage = 'linear-gradient(rgba(0,0,0,.55), rgba(0,0,0,.55)), url("' + imageUrl(image.ItemId, image.ImageType, 480) + '")';
            button.classList.add('randomCard-withImage');
        }
        return button;
    }

    function buildCard(container, settings, image) {
        var sibling = container.querySelector(':scope > .card:not([' + CARD_ATTR + '])');
        var label = cardLabel(settings);
        var cardClass = sibling ? sibling.className : 'card overflowBackdropCard card-hoverable';
        var padderSource = sibling ? sibling.querySelector('.cardPadder') : null;
        var padderClass = padderSource ? padderSource.className : 'cardPadder cardPadder-overflowBackdrop';
        var boxSource = sibling ? sibling.querySelector('.cardBox') : null;
        var boxClass = boxSource ? boxSource.className : 'cardBox cardBox-bottompadded';
        var siblingText = sibling ? sibling.querySelector('.cardText') : null;
        var hasFooter = !sibling || !!siblingText;

        var overlay = [];
        if (showsLogo(settings)) {
            overlay.push(logoNode(settings, image));
        }
        if (showsText(settings) && !hasFooter) {
            overlay.push(el('span', { className: 'randomCard-label', text: label }));
        }

        var imageContainer = el('a', {
            href: '#',
            className: 'cardImageContainer coveredImage cardContent randomCard-image',
            'aria-label': t('cardAria'),
            title: label,
            onclick: onCardClick
        }, [el('div', { className: 'randomCard-overlay' }, overlay)]);
        if (image) {
            imageContainer.style.backgroundImage = 'url("' + imageUrl(image.ItemId, image.ImageType, 640) + '")';
        } else {
            imageContainer.classList.add('randomCard-noImage');
        }

        var boxChildren = [
            el('div', { className: 'cardScalable' }, [
                el('div', { className: padderClass.replace('lazy-hidden-children', '') }),
                imageContainer
            ])
        ];
        if (hasFooter) {
            var footerClass = siblingText ? siblingText.className : 'cardText cardTextCentered cardText-first';
            boxChildren.push(el('div', { className: footerClass }, [
                el('bdi', {}, [el('a', {
                    href: '#',
                    className: 'itemAction textActionButton randomCard-title',
                    text: showsText(settings) ? label : ' ',
                    onclick: onCardClick
                })])
            ]));
        }

        var card = el('div', {
            className: cardClass.replace(/\bcard-withuserdata\b/g, '') + ' randomCard',
            'data-action': 'none'
        }, [el('div', { className: boxClass }, boxChildren)]);
        card.removeAttribute('data-id');
        card.setAttribute(CARD_ATTR, 'card');
        return card;
    }

    function insertCard(container, settings, image) {
        if (container.querySelector(':scope > [' + CARD_ATTR + ']')) {
            return;
        }
        var useButton = container.classList.contains('homeLibraryButtonContainer')
            || !!container.querySelector(':scope > .homeLibraryButton');
        if (!useButton && !container.querySelector(':scope > .card')) {
            // The section is not rendered yet.
            return;
        }
        var node = useButton ? buildButtonCard(settings, image) : buildCard(container, settings, image);
        if (settings.Position === 'First') {
            container.insertBefore(node, container.firstChild);
        } else {
            container.appendChild(node);
        }
    }

    function refreshCards() {
        state.scheduled = false;
        if (!getApiClient()) {
            return;
        }
        var containers = findMyMediaContainers().filter(function (container) {
            return !container.querySelector(':scope > [' + CARD_ATTR + ']');
        });
        if (!containers.length) {
            return;
        }
        ensureStyle();
        loadSettings().then(function (settings) {
            if (!settings || !settings.EnableCard) {
                return null;
            }
            return loadCardImage().then(function (image) {
                containers.forEach(function (container) {
                    if (document.body.contains(container)) {
                        insertCard(container, settings, image);
                    }
                });
            });
        }).catch(function (err) {
            console.warn('[RandomCard] cannot add the card', err);
        });
    }

    function scheduleRefresh() {
        if (state.scheduled) {
            return;
        }
        state.scheduled = true;
        setTimeout(refreshCards, 120);
    }

    // ------------------------------------------------------------------ page

    function pageBackground() {
        var candidates = [document.querySelector('.skinBody'), document.body, document.documentElement];
        for (var i = 0; i < candidates.length; i++) {
            if (!candidates[i]) {
                continue;
            }
            var color = getComputedStyle(candidates[i]).backgroundColor;
            if (color && color !== 'transparent' && color !== 'rgba(0, 0, 0, 0)') {
                return color;
            }
        }
        return '#101010';
    }

    function checkbox(id, label, checked) {
        var input = el('input', { type: 'checkbox', id: id, className: 'emby-checkbox' });
        input.checked = !!checked;
        return el('label', { className: 'emby-checkbox-label randomCard-checkbox', 'for': id }, [
            input,
            el('span', { className: 'checkboxLabel', text: label }),
            el('span', { className: 'checkboxOutline' }, [
                el('span', { className: 'material-icons checkboxIcon checkboxIcon-checked check', 'aria-hidden': 'true' }),
                el('span', { className: 'material-icons checkboxIcon checkboxIcon-unchecked', 'aria-hidden': 'true' })
            ])
        ]);
    }

    function button(text, className, onClick, attrs) {
        var all = { type: 'button', className: 'emby-button ' + (className || 'raised'), onclick: onClick };
        Object.keys(attrs || {}).forEach(function (k) { all[k] = attrs[k]; });
        return el('button', all, [el('span', { text: text })]);
    }

    function closePage() {
        if (!state.page) {
            return;
        }
        var page = state.page;
        state.page = null;
        document.removeEventListener('keydown', page.onKeyDown, true);
        window.removeEventListener('hashchange', closePage);
        window.removeEventListener('popstate', closePage);
        page.root.remove();
        document.documentElement.classList.remove('randomCardPage-open');
        if (page.opener && document.body.contains(page.opener)) {
            page.opener.focus();
        }
    }

    function openPage() {
        if (state.page) {
            return state.page;
        }
        ensureStyle();
        var settings = state.settings || {
            EnableGenresMode: true, EnableSimilarMode: true, EnableRecommendedMode: true, EnableRandomMode: true
        };

        var page = {
            kind: 'All',
            tab: null,
            genres: [],
            selectedGenres: {},
            seeds: [],
            lastRequest: null,
            excluded: [],
            opener: document.activeElement
        };

        var excludePlayed = checkbox('randomCardExcludePlayed', t('excludePlayed'), settings.ExcludePlayedByDefault);
        var kindButtons = el('div', { className: 'randomCard-segmented', role: 'radiogroup' });
        [['All', 'kindAll'], ['Movie', 'kindMovie'], ['Series', 'kindSeries']].forEach(function (pair) {
            kindButtons.appendChild(button(t(pair[1]), 'raised randomCard-kind', function () {
                setKind(pair[0]);
            }, { 'data-kind': pair[0], role: 'radio' }));
        });

        var tabs = el('div', { className: 'randomCard-tabs', role: 'tablist' });
        var panels = el('div', { className: 'randomCard-panels' });
        var result = el('div', { className: 'randomCard-result', 'aria-live': 'polite' });

        var modes = [];
        if (settings.EnableGenresMode !== false) {
            modes.push({ id: 'genres', label: t('tabGenres'), build: buildGenresPanel });
        }
        if (settings.EnableSimilarMode !== false) {
            modes.push({ id: 'similar', label: t('tabSimilar'), build: buildSimilarPanel });
        }
        if (settings.EnableRecommendedMode !== false) {
            modes.push({ id: 'recommended', label: t('tabRecommended'), build: buildRecommendedPanel });
        }
        if (settings.EnableRandomMode !== false) {
            modes.push({ id: 'random', label: t('tabRandom'), build: buildRandomPanel });
        }

        modes.forEach(function (mode) {
            tabs.appendChild(button(mode.label, 'randomCard-tab', function () {
                selectTab(mode.id);
            }, { 'data-tab': mode.id, role: 'tab' }));
            var panel = el('div', { className: 'randomCard-panel hide', 'data-panel': mode.id, role: 'tabpanel' });
            mode.build(panel);
            panels.appendChild(panel);
        });

        var backButton = el('button', {
            type: 'button',
            className: 'paper-icon-button-light headerButton randomCard-back',
            title: t('back'),
            'aria-label': t('back'),
            onclick: closePage
        }, [el('span', { className: 'material-icons arrow_back', 'aria-hidden': 'true' })]);

        var root = el('div', {
            className: 'randomCardPage',
            role: 'dialog',
            'aria-modal': 'true',
            'aria-labelledby': 'randomCardPageTitle'
        }, [
            el('div', { className: 'randomCardPage-header' }, [
                backButton,
                el('h1', { id: 'randomCardPageTitle', className: 'pageTitle randomCardPage-title', text: t('pageTitle') })
            ]),
            el('div', { className: 'randomCardPage-content padded-left padded-right' }, [
                el('div', { className: 'randomCard-filters' }, [kindButtons, excludePlayed]),
                tabs,
                panels,
                result
            ])
        ]);
        root.style.backgroundColor = pageBackground();

        page.root = root;
        page.result = result;
        page.onKeyDown = function (e) {
            if (e.key === 'Escape' || e.key === 'Backspace' && e.target === document.body) {
                e.preventDefault();
                e.stopPropagation();
                closePage();
            }
        };
        state.page = page;

        document.body.appendChild(root);
        document.documentElement.classList.add('randomCardPage-open');
        document.addEventListener('keydown', page.onKeyDown, true);
        window.addEventListener('hashchange', closePage);
        window.addEventListener('popstate', closePage);

        setKind('All');
        if (modes.length) {
            selectTab(modes[0].id);
        }
        backButton.focus();

        // Refresh settings in background (the page may have been opened before they were loaded).
        loadSettings().catch(function () { /* ignored */ });
        return page;

        // --------------------------------------------------------- helpers

        function isExcludePlayed() {
            return root.querySelector('#randomCardExcludePlayed').checked;
        }

        function setKind(kind) {
            page.kind = kind;
            Array.prototype.forEach.call(kindButtons.querySelectorAll('[data-kind]'), function (b) {
                var active = b.getAttribute('data-kind') === kind;
                b.classList.toggle('button-submit', active);
                b.setAttribute('aria-checked', active ? 'true' : 'false');
            });
            if (page.tab === 'genres') {
                loadGenres();
            }
        }

        function selectTab(id) {
            page.tab = id;
            Array.prototype.forEach.call(tabs.querySelectorAll('[data-tab]'), function (b) {
                var active = b.getAttribute('data-tab') === id;
                b.classList.toggle('randomCard-tab-active', active);
                b.setAttribute('aria-selected', active ? 'true' : 'false');
            });
            Array.prototype.forEach.call(panels.querySelectorAll('[data-panel]'), function (p) {
                p.classList.toggle('hide', p.getAttribute('data-panel') !== id);
            });
            if (id === 'genres') {
                loadGenres();
            }
        }

        function message(text, className) {
            result.innerHTML = '';
            result.appendChild(el('p', { className: 'randomCard-message ' + (className || ''), text: text }));
        }

        function suggest(body, keepExcluded) {
            if (!keepExcluded) {
                page.excluded = [];
            }
            body.ExcludePlayed = isExcludePlayed();
            body.ExcludeItemIds = page.excluded.slice();
            page.lastRequest = body;
            message(t('loading'), 'randomCard-loading');
            return request('POST', 'RandomCard/Suggest', {}, body).then(function (suggestion) {
                if (!suggestion) {
                    message(t('nothingFound'));
                    return;
                }
                page.excluded.push(suggestion.ItemId);
                renderResult(suggestion);
            }).catch(function (err) {
                console.error('[RandomCard]', err);
                message(t('error'), 'randomCard-error');
            });
        }

        function renderResult(item) {
            result.innerHTML = '';
            var meta = [];
            meta.push(item.Kind === 'Series' ? t('series') : t('movie'));
            if (item.Year) {
                meta.push(String(item.Year));
            }
            if (item.CommunityRating) {
                meta.push('★ ' + Number(item.CommunityRating).toFixed(1));
            }
            if (item.Played) {
                meta.push(t('played'));
            }

            var reasons = el('ul', { className: 'randomCard-reasons' });
            function reason(label, values) {
                if (values && values.length) {
                    reasons.appendChild(el('li', {}, [el('strong', { text: label + ' : ' }), values.slice(0, 5).join(', ')]));
                }
            }
            if (item.IsFallback) {
                reasons.appendChild(el('li', { text: t('reasonFallback') }));
            } else if (item.Mode === 'Random' || item.Mode === 'Genres') {
                reason(t('reasonGenres'), item.SharedGenres);
                reasons.appendChild(el('li', { text: t('reasonRandom', item.CandidateCount) }));
            } else {
                reason(t('reasonLinked'), item.LinkedTo);
                reason(t('reasonGenres'), item.SharedGenres);
                reason(t('reasonActors'), item.SharedActors);
                reason(t('reasonDirectors'), item.SharedDirectors);
                reason(t('reasonStudios'), item.SharedStudios);
                reason(t('reasonTags'), item.SharedTags);
            }

            var art = el('div', { className: 'randomCard-resultArt' });
            art.style.backgroundImage = 'url("' + imageUrl(item.ItemId, item.HasBackdrop ? 'Backdrop' : 'Primary', 1280) + '")';
            if (item.HasLogo) {
                art.appendChild(el('img', { className: 'randomCard-resultLogo', src: imageUrl(item.ItemId, 'Logo', 500), alt: '' }));
            }

            var client = getApiClient();
            var detailsHash = '#/details?id=' + encodeURIComponent(item.ItemId) + (client ? '&serverId=' + encodeURIComponent(client.serverId()) : '');

            result.appendChild(el('div', { className: 'randomCard-resultCard', 'data-item-id': item.ItemId }, [
                art,
                el('div', { className: 'randomCard-resultInfo' }, [
                    el('h2', { className: 'randomCard-resultTitle', text: item.Name }),
                    el('div', { className: 'randomCard-resultMeta', text: meta.join(' • ') }),
                    item.Genres && item.Genres.length ? el('div', { className: 'randomCard-resultGenres', text: item.Genres.join(', ') }) : null,
                    reasons,
                    item.Overview ? el('p', { className: 'randomCard-resultOverview', text: item.Overview }) : null,
                    el('div', { className: 'randomCard-resultActions' }, [
                        button(t('openDetails'), 'raised button-submit randomCard-open', function () {
                            closePage();
                            window.location.hash = detailsHash;
                        }),
                        button(t('another'), 'raised randomCard-another', function () {
                            if (page.lastRequest) {
                                suggest(page.lastRequest, true);
                            }
                        })
                    ])
                ])
            ]));
        }

        // ---------------------------------------------------------- genres

        function buildGenresPanel(panel) {
            panel.appendChild(el('p', { className: 'fieldDescription', text: t('genresHelp') }));
            panel.appendChild(el('div', { className: 'randomCard-chips randomCard-genres' }));
            panel.appendChild(checkbox('randomCardMatchAll', t('matchAllGenres'), false));
            panel.appendChild(button(t('findGenres'), 'raised button-submit randomCard-go', function () {
                var genres = Object.keys(page.selectedGenres).filter(function (g) { return page.selectedGenres[g]; });
                if (!genres.length) {
                    message(t('selectGenre'));
                    return;
                }
                suggest({
                    Mode: 'Genres',
                    Kind: page.kind,
                    Genres: genres,
                    MatchAllGenres: root.querySelector('#randomCardMatchAll').checked
                });
            }, { 'data-action': 'genres' }));
        }

        function loadGenres() {
            var holder = root.querySelector('.randomCard-genres');
            var kind = page.kind;
            request('GET', 'RandomCard/Genres', { kind: kind }).then(function (genres) {
                if (kind !== page.kind) {
                    return;
                }
                holder.innerHTML = '';
                // Forget the selected genres that do not exist for this kind of media.
                var available = {};
                (genres || []).forEach(function (genre) { available[genre.Name] = true; });
                Object.keys(page.selectedGenres).forEach(function (name) {
                    if (!available[name]) {
                        delete page.selectedGenres[name];
                    }
                });
                if (!genres || !genres.length) {
                    holder.appendChild(el('p', { className: 'randomCard-message', text: t('noGenres') }));
                    return;
                }
                genres.forEach(function (genre) {
                    var count = kind === 'Movie' ? genre.MovieCount : kind === 'Series' ? genre.SeriesCount : genre.MovieCount + genre.SeriesCount;
                    var chip = button(genre.Name + ' (' + count + ')', 'randomCard-chip', function () {
                        page.selectedGenres[genre.Name] = !page.selectedGenres[genre.Name];
                        chip.classList.toggle('randomCard-chip-active', !!page.selectedGenres[genre.Name]);
                        chip.setAttribute('aria-pressed', page.selectedGenres[genre.Name] ? 'true' : 'false');
                    }, { 'data-genre': genre.Name, 'aria-pressed': page.selectedGenres[genre.Name] ? 'true' : 'false' });
                    chip.classList.toggle('randomCard-chip-active', !!page.selectedGenres[genre.Name]);
                    holder.appendChild(chip);
                });
            }).catch(function () {
                holder.innerHTML = '';
                holder.appendChild(el('p', { className: 'randomCard-message randomCard-error', text: t('error') }));
            });
        }

        // --------------------------------------------------------- similar

        function buildSimilarPanel(panel) {
            var results = el('div', { className: 'randomCard-searchResults' });
            var selected = el('div', { className: 'randomCard-chips randomCard-seeds' });
            var timer = null;
            var input = el('input', {
                type: 'search',
                className: 'emby-input randomCard-search',
                placeholder: t('searchPlaceholder'),
                'aria-label': t('searchPlaceholder'),
                autocomplete: 'off'
            });
            input.addEventListener('input', function () {
                clearTimeout(timer);
                timer = setTimeout(search, 250);
            });

            function search() {
                var term = input.value.trim();
                if (term.length < 2) {
                    results.innerHTML = '';
                    return;
                }
                request('GET', 'RandomCard/Search', { term: term, kind: 'All' }).then(function (items) {
                    if (input.value.trim() !== term) {
                        return;
                    }
                    results.innerHTML = '';
                    if (!items || !items.length) {
                        results.appendChild(el('p', { className: 'randomCard-message', text: t('noSearchResult') }));
                        return;
                    }
                    items.forEach(function (item) {
                        var text = item.Name + (item.Year ? ' (' + item.Year + ')' : '') + ' • ' + (item.Kind === 'Series' ? t('series') : t('movie'));
                        results.appendChild(button(text, 'randomCard-searchResult', function () {
                            addSeed(item);
                        }, { 'data-item-id': item.ItemId }));
                    });
                }).catch(function () {
                    results.innerHTML = '';
                });
            }

            function addSeed(item) {
                if (page.seeds.some(function (s) { return s.ItemId === item.ItemId; }) || page.seeds.length >= 10) {
                    return;
                }
                page.seeds.push(item);
                renderSeeds();
                input.value = '';
                results.innerHTML = '';
                input.focus();
            }

            function renderSeeds() {
                selected.innerHTML = '';
                page.seeds.forEach(function (item) {
                    var chip = button(item.Name + ' ×', 'randomCard-chip randomCard-chip-active randomCard-seed', function () {
                        page.seeds = page.seeds.filter(function (s) { return s.ItemId !== item.ItemId; });
                        renderSeeds();
                    }, { title: t('remove'), 'data-item-id': item.ItemId });
                    selected.appendChild(chip);
                });
            }

            panel.appendChild(el('p', { className: 'fieldDescription', text: t('similarHelp') }));
            panel.appendChild(el('div', { className: 'inputContainer randomCard-searchContainer' }, [input]));
            panel.appendChild(results);
            panel.appendChild(el('h3', { className: 'randomCard-subtitle', text: t('selectedTitles') }));
            panel.appendChild(selected);
            panel.appendChild(button(t('findSimilar'), 'raised button-submit randomCard-go', function () {
                if (!page.seeds.length) {
                    message(t('selectSeed'));
                    return;
                }
                suggest({
                    Mode: 'Similar',
                    Kind: page.kind,
                    SeedItemIds: page.seeds.map(function (s) { return s.ItemId; })
                });
            }, { 'data-action': 'similar' }));
        }

        // ----------------------------------------------------- recommended

        function buildRecommendedPanel(panel) {
            panel.appendChild(el('p', { className: 'fieldDescription', text: t('recommendedHelp') }));
            panel.appendChild(el('div', { className: 'randomCard-actions' }, [
                button(t('recommendMovie'), 'raised button-submit randomCard-go', function () {
                    suggest({ Mode: 'Recommended', Kind: 'Movie' });
                }, { 'data-action': 'recommend-movie' }),
                button(t('recommendSeries'), 'raised button-submit randomCard-go', function () {
                    suggest({ Mode: 'Recommended', Kind: 'Series' });
                }, { 'data-action': 'recommend-series' })
            ]));
        }

        // ---------------------------------------------------------- random

        function buildRandomPanel(panel) {
            panel.appendChild(el('p', { className: 'fieldDescription', text: t('randomHelp') }));
            panel.appendChild(button(t('randomButton'), 'raised button-submit randomCard-go randomCard-big', function () {
                suggest({ Mode: 'Random', Kind: page.kind });
            }, { 'data-action': 'random' }));
        }
    }

    // ------------------------------------------------------------------ boot

    function start() {
        var observer = new MutationObserver(function (mutations) {
            for (var i = 0; i < mutations.length; i++) {
                if (mutations[i].addedNodes && mutations[i].addedNodes.length) {
                    scheduleRefresh();
                    return;
                }
            }
        });
        observer.observe(document.body, { childList: true, subtree: true });
        window.addEventListener('hashchange', scheduleRefresh);
        document.addEventListener('viewshow', scheduleRefresh, true);
        scheduleRefresh();
    }

    window.RandomCard = {
        loaded: true,
        version: '1.0.0',
        open: openPage,
        close: closePage,
        refresh: refreshCards,
        findMyMediaContainers: findMyMediaContainers,
        strings: STRINGS
    };

    if (document.body) {
        start();
    } else {
        document.addEventListener('DOMContentLoaded', start);
    }
})();
