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
            kindLabel: 'Type de média',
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
            matchAllGenresHelp: 'Décoché : un titre ayant au moins un des genres choisis suffit.',
            noGenres: 'Aucun genre disponible.',
            findGenres: 'Trouver',
            similarHelp: 'Ajoutez des titres que vous avez aimés : la suggestion leur sera liée par les genres, les acteurs, les réalisateurs, les sociétés de production ou les thématiques.',
            searchLabel: 'Rechercher un titre',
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
            remove: 'Retirer',
            add: 'Ajouter',
            suggestion: 'Suggestion'
        },
        en: {
            cardText: 'Random',
            cardAria: 'Find a random movie or series',
            pageTitle: 'Find a random media',
            back: 'Back',
            kindLabel: 'Media type',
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
            matchAllGenresHelp: 'Unticked: a title with at least one of the selected genres is enough.',
            noGenres: 'No genre available.',
            findGenres: 'Find',
            similarHelp: 'Add titles you liked: the suggestion will be linked to them by genres, actors, directors, production companies or themes.',
            searchLabel: 'Search a title',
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
            remove: 'Remove',
            add: 'Add',
            suggestion: 'Suggestion'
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

    /** True in the Jellyfin TV layout (LG webOS, Samsung Tizen, Android TV...). */
    function isTv() {
        return document.documentElement.classList.contains('layout-tv');
    }

    /**
     * jellyfin-web adds "show-focus" to its buttons in the TV layout (emby-button, paper-icon-button-light,
     * cards): that class carries the focus highlight of the themes.
     */
    function addTvFocus(node) {
        if (isTv() && /(^|\s)(emby-button|paper-icon-button-light|card)(\s|$)/.test(node.className)) {
            node.classList.add('show-focus');
        }
        return node;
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
        if (tag === 'button') {
            addTvFocus(node);
        }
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

    // A single delegated listener (capture phase, on the document): it keeps working when the card
    // is re-rendered or cloned by Jellyfin / Home Screen Sections, and when a theme puts an overlay
    // (pseudo-elements, cardOverlayContainer...) above the image.
    function onDocumentClick(e) {
        var target = e.target && e.target.closest ? e.target.closest('[' + CARD_ATTR + ']') : null;
        if (!target || e.button > 0) {
            return;
        }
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
            title: label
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

        // In the TV layout the cards are <button> elements, focused as a whole (.card:focus), with nothing
        // focusable inside. Elsewhere the image is a link, as in the library cards.
        var asButton = sibling ? sibling.tagName === 'BUTTON' : isTv();
        var imageContainer = el(asButton ? 'div' : 'a', {
            href: asButton ? null : '#',
            className: 'cardImageContainer coveredImage cardContent randomCard-image',
            'aria-label': asButton ? null : t('cardAria'),
            title: asButton ? null : label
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
                el('bdi', {}, [el(asButton ? 'span' : 'a', {
                    href: asButton ? null : '#',
                    tabindex: asButton ? null : '-1',
                    className: 'itemAction textActionButton randomCard-title',
                    text: showsText(settings) ? label : ' '
                })])
            ]));
        }

        var card = el(asButton ? 'button' : 'div', {
            type: asButton ? 'button' : null,
            className: cardClass.replace(/\bcard-withuserdata\b/g, '') + ' randomCard',
            'data-action': 'none',
            'aria-label': asButton ? t('cardAria') : null,
            title: asButton ? label : null
        }, [el('div', { className: boxClass }, boxChildren)]);
        // Themes size and style the library cards through these attributes
        // (e.g. .overflowBackdropCard[data-type="CollectionFolder"] .cardPadder-overflowBackdrop).
        if (sibling) {
            ['data-type', 'data-isfolder'].forEach(function (name) {
                if (sibling.hasAttribute(name)) {
                    card.setAttribute(name, sibling.getAttribute(name));
                }
            });
        }
        card.setAttribute(CARD_ATTR, 'card');
        card.addEventListener('contextmenu', function (e) {
            e.stopPropagation();
        });
        return card;
    }

    /**
     * Makes the card look exactly like its neighbours whatever the theme: same image ratio and,
     * when the theme hides the library names, the text moves on the image like a library image.
     */
    function syncCard(card) {
        var sibling = card.parentElement ? card.parentElement.querySelector(':scope > .card:not([' + CARD_ATTR + '])') : null;
        var padder = card.querySelector('.cardPadder');
        var siblingPadder = sibling ? sibling.querySelector('.cardPadder') : null;
        if (!siblingPadder || !padder || !siblingPadder.offsetWidth) {
            return;
        }
        padder.style.paddingBottom = '';
        var ratio = siblingPadder.offsetHeight / siblingPadder.offsetWidth;
        var own = padder.offsetWidth ? padder.offsetHeight / padder.offsetWidth : ratio;
        if (ratio > 0 && Math.abs(ratio - own) > 0.005) {
            padder.style.paddingBottom = (ratio * 100).toFixed(3) + '%';
        }

        var siblingText = sibling.querySelector('.cardText');
        var footer = card.querySelector('.cardText');
        var footerHidden = !siblingText || getComputedStyle(siblingText).display === 'none';
        if (footer) {
            footer.style.display = footerHidden ? 'none' : '';
        }
        var overlay = card.querySelector('.randomCard-overlay');
        var label = overlay ? overlay.querySelector('.randomCard-label') : null;
        var settings = state.settings;
        var wantsLabel = footerHidden && !!footer && settings && showsText(settings);
        if (wantsLabel && !label) {
            overlay.appendChild(el('span', { className: 'randomCard-label', text: cardLabel(settings) }));
        } else if (!wantsLabel && label && footer) {
            label.remove();
        }
    }

    function syncCards() {
        Array.prototype.forEach.call(document.querySelectorAll('.card[' + CARD_ATTR + ']'), syncCard);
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
        syncCards();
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
                // Once laid out (and again when lazy images / theme styles are applied).
                requestAnimationFrame(syncCards);
                setTimeout(syncCards, 1000);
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
    // The page follows the jellyfin-web page model: a ".page.libraryPage" shown in place of the
    // home page (the Jellyfin header stays visible), "emby-tabs" tabs, ".verticalSection" sections,
    // emby-select / emby-checkbox / emby-input controls, cards built like cardBuilder's and a
    // result laid out like the details page (itemMiscInfo, detailsGroupItem, detailButton).

    function icon(name, className) {
        return el('span', { className: 'material-icons ' + name + (className ? ' ' + className : ''), 'aria-hidden': 'true' });
    }

    function checkbox(id, label, checked, attrs) {
        var inputAttrs = { type: 'checkbox', id: id, className: 'emby-checkbox' };
        Object.keys(attrs || {}).forEach(function (k) { inputAttrs[k] = attrs[k]; });
        var input = el('input', inputAttrs);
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

    function button(text, className, onClick, attrs, iconName) {
        var all = { type: 'button', className: 'emby-button ' + (className || 'raised'), onclick: onClick };
        Object.keys(attrs || {}).forEach(function (k) { all[k] = attrs[k]; });
        return el('button', all, [iconName ? icon(iconName) : null, el('span', { text: text })]);
    }

    function select(id, label, options, onChange) {
        var input = el('select', { id: id, className: 'emby-select-withcolor emby-select' + (isTv() ? ' emby-select-focusscale' : ''), onchange: onChange },
            options.map(function (option) { return el('option', { value: option[0], text: option[1] }); }));
        return el('div', { className: 'selectContainer' }, [
            el('label', { className: 'selectLabel', 'for': id, text: label }),
            input,
            el('div', { className: 'selectArrowContainer' }, [
                el('div', { style: 'visibility:hidden;display:none;', text: '0' }),
                icon('keyboard_arrow_down', 'selectArrow')
            ])
        ]);
    }

    function section(title, children, className) {
        return el('div', { className: 'verticalSection ' + (className || '') }, [
            title ? el('div', { className: 'sectionTitleContainer' }, [el('h2', { className: 'sectionTitle', text: title })]) : null
        ].concat(children));
    }

    /** A card built like jellyfin-web's cardBuilder ("portrait" shape). */
    function itemCard(item, options) {
        // TV layout: the whole card is the button (focus highlight of the themes, no nested focusable).
        var tv = isTv() && !!options.onClick;
        var imageContainer = el(tv ? 'div' : 'a', {
            href: tv ? null : '#',
            className: 'cardImageContainer coveredImage cardContent',
            'aria-label': tv ? null : item.Name,
            onclick: tv ? null : function (e) {
                e.preventDefault();
                options.onClick(item);
            }
        });
        if (item.HasPrimary !== false) {
            imageContainer.style.backgroundImage = 'url("' + imageUrl(item.ItemId, 'Primary', 400) + '")';
        } else {
            imageContainer.appendChild(icon(item.Kind === 'Series' ? 'tv' : 'movie', 'cardImageIcon'));
        }
        var scalable = el('div', { className: 'cardScalable' }, [
            el('div', { className: 'cardPadder cardPadder-portrait' }),
            imageContainer
        ]);
        if (options.overlayIcon && !tv) {
            scalable.appendChild(el('div', { className: 'cardOverlayContainer randomCard-cardOverlay' }, [
                el('button', {
                    type: 'button',
                    className: 'cardOverlayButton cardOverlayButton-hover paper-icon-button-light',
                    title: options.overlayTitle,
                    'aria-label': options.overlayTitle,
                    onclick: function (e) {
                        e.preventDefault();
                        e.stopPropagation();
                        options.onClick(item);
                    }
                }, [icon(options.overlayIcon, 'cardOverlayButtonIcon cardOverlayButtonIcon-hover')])
            ]));
        }
        var secondary = [item.Year, item.Kind === 'Series' ? t('series') : t('movie')].filter(Boolean).join(' • ');
        return el(tv ? 'button' : 'div', {
            type: tv ? 'button' : null,
            className: 'card portraitCard ' + (tv ? '' : 'card-hoverable ') + (options.className || ''),
            'data-item-id': item.ItemId,
            'aria-label': tv ? (options.overlayTitle ? options.overlayTitle + ' : ' : '') + item.Name : null,
            onclick: tv ? function (e) {
                e.preventDefault();
                options.onClick(item);
            } : null
        }, [el('div', { className: 'cardBox cardBox-bottompadded' }, [
            scalable,
            el('div', { className: 'cardText cardTextCentered cardText-first' }, [el('bdi', { text: item.Name })]),
            el('div', { className: 'cardText cardTextCentered cardText-secondary' }, [el('bdi', { text: secondary })])
        ])]);
    }

    function onPopState() {
        closePage({ fromHistory: true });
    }

    function onHashChange() {
        closePage({ fromHistory: true });
    }

    /**
     * Closes the page. Returns a promise resolved once the history entry added by openPage is gone.
     */
    function closePage(options) {
        var page = state.page;
        if (!page) {
            return Promise.resolve();
        }
        state.page = null;
        document.removeEventListener('keydown', page.onKeyDown, true);
        window.removeEventListener('hashchange', onHashChange);
        window.removeEventListener('popstate', onPopState);
        page.root.remove();
        document.documentElement.classList.remove('randomCardPage-open');
        if (page.hiddenPage) {
            page.hiddenPage.classList.remove('randomCard-hiddenPage');
        }
        if (options && options.fromHistory && window.location.href !== page.href) {
            // Navigation to another page: nothing to restore.
            return Promise.resolve();
        }
        window.scrollTo(0, page.scrollY || 0);
        if (page.opener && document.body.contains(page.opener) && page.opener.focus) {
            page.opener.focus({ preventScroll: true });
        }
        if (options && options.fromHistory || !page.pushedState || !history.state || !history.state.randomCardPage) {
            return Promise.resolve();
        }
        // Remove the history entry of the page, as the browser "back" button would.
        return new Promise(function (resolve) {
            var done = false;
            function finish() {
                if (!done) {
                    done = true;
                    window.removeEventListener('popstate', finish);
                    resolve();
                }
            }
            window.addEventListener('popstate', finish);
            setTimeout(finish, 500);
            history.back();
        });
    }

    /**
     * Closes the page when Jellyfin navigated elsewhere. The 12.x router navigates with
     * history.pushState, which raises neither "hashchange" nor "popstate".
     */
    function checkNavigation() {
        var page = state.page;
        if (page && (window.location.href !== page.href || !document.body.contains(page.root))) {
            closePage({ fromHistory: true });
        }
    }

    function openPage() {
        // A page removed from the DOM by someone else must never block the card.
        checkNavigation();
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
            selectedGenres: {},
            seeds: [],
            lastRequest: null,
            excluded: [],
            opener: document.activeElement,
            scrollY: window.scrollY
        };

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

        var slider = el('div', { className: 'emby-tabs-slider', role: 'tablist' });
        var tabs = el('div', { className: 'emby-tabs sectionTabs randomCard-tabs focuscontainer-x padded-left padded-right' }, [slider]);
        var panels = el('div', { className: 'randomCard-panels' });
        var result = el('div', { className: 'randomCard-result', 'aria-live': 'polite' });

        modes.forEach(function (mode) {
            slider.appendChild(el('button', {
                type: 'button',
                className: 'emby-tab-button emby-button randomCard-tab',
                'data-tab': mode.id,
                role: 'tab',
                onclick: function () { selectTab(mode.id); }
            }, [el('div', { className: 'emby-button-foreground', text: mode.label })]));
            var panel = el('div', { className: 'randomCard-panel hide', 'data-panel': mode.id, role: 'tabpanel' });
            mode.build(panel);
            panels.appendChild(panel);
        });

        var backButton = el('button', {
            type: 'button',
            className: 'paper-icon-button-light headerButton randomCard-back',
            title: t('back'),
            'aria-label': t('back'),
            onclick: function () { closePage(); }
        }, [icon('arrow_back')]);

        var filters = el('div', { className: 'verticalSection randomCard-filters' }, [
            select('randomCardKind', t('kindLabel'), [['All', t('kindAll')], ['Movie', t('kindMovie')], ['Series', t('kindSeries')]], function (e) {
                setKind(e.target.value);
            }),
            checkbox('randomCardExcludePlayed', t('excludePlayed'), settings.ExcludePlayedByDefault)
        ]);

        var root = el('div', {
            id: 'randomCardPage',
            // noSecondaryNavPage: no tabs in the Jellyfin header, so no room is kept for them.
            className: 'page libraryPage noSecondaryNavPage randomCardPage',
            'data-role': 'page',
            'aria-labelledby': 'randomCardPageTitle'
        }, [
            el('div', { className: 'randomCardPage-header padded-left padded-right' }, [
                backButton,
                el('h1', { id: 'randomCardPageTitle', className: 'randomCardPage-title', text: t('pageTitle') })
            ]),
            modes.length > 1 ? tabs : null,
            el('div', { className: 'randomCardPage-content padded-left padded-right padded-bottom-page' }, [
                filters,
                panels,
                result
            ])
        ]);

        page.root = root;
        page.result = result;
        page.onKeyDown = function (e) {
            if (e.key === 'Escape' && !document.querySelector('.dialogContainer')) {
                e.preventDefault();
                e.stopPropagation();
                closePage();
            }
        };
        state.page = page;

        // Shown in place of the current page, like a page of the Jellyfin router.
        var current = page.opener && page.opener.closest ? page.opener.closest('.page') : null;
        current = current || document.querySelector('.mainAnimatedPage:not(.hide)');
        if (current && current.parentNode) {
            current.parentNode.insertBefore(root, current.nextSibling);
            current.classList.add('randomCard-hiddenPage');
            page.hiddenPage = current;
        } else {
            root.classList.add('randomCardPage-standalone');
            document.body.appendChild(root);
        }
        document.documentElement.classList.add('randomCardPage-open');
        window.scrollTo(0, 0);

        // A history entry, so that the "back" button of the browser / phone closes the page.
        try {
            history.pushState({ randomCardPage: true }, '', window.location.href);
            page.pushedState = true;
        } catch (err) {
            page.pushedState = false;
        }
        page.href = window.location.href;
        document.addEventListener('keydown', page.onKeyDown, true);
        window.addEventListener('hashchange', onHashChange);
        window.addEventListener('popstate', onPopState);

        setKind('All');
        if (modes.length) {
            selectTab(modes[0].id);
        }
        // With a remote control the focus starts on the first tab, as on the Jellyfin pages.
        var firstFocus = isTv() ? slider.querySelector('.emby-tab-button-active') : null;
        (firstFocus || backButton).focus({ preventScroll: true });

        // Refresh settings in background (the page may have been opened before they were loaded).
        loadSettings().catch(function () { /* ignored */ });
        return page;

        // --------------------------------------------------------- helpers

        function isExcludePlayed() {
            return root.querySelector('#randomCardExcludePlayed').checked;
        }

        function setKind(kind) {
            page.kind = kind;
            root.querySelector('#randomCardKind').value = kind;
            if (page.tab === 'genres') {
                loadGenres();
            }
        }

        function selectTab(id) {
            if (page.tab !== id) {
                result.innerHTML = '';
                page.lastRequest = null;
            }
            page.tab = id;
            Array.prototype.forEach.call(slider.querySelectorAll('[data-tab]'), function (b) {
                var active = b.getAttribute('data-tab') === id;
                b.classList.toggle('emby-tab-button-active', active);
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
            result.appendChild(section(null, [el('p', { className: 'fieldDescription randomCard-message ' + (className || ''), text: text })]));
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

        function openDetails(item) {
            var client = getApiClient();
            var hash = '#/details?id=' + encodeURIComponent(item.ItemId) + (client ? '&serverId=' + encodeURIComponent(client.serverId()) : '');
            closePage().then(function () {
                window.location.hash = hash;
            });
        }

        function renderResult(item) {
            result.innerHTML = '';
            var misc = el('div', { className: 'itemMiscInfo itemMiscInfo-primary randomCard-resultMeta' });
            function miscItem(text, iconName) {
                misc.appendChild(el('div', { className: 'mediaInfoItem' }, [iconName ? icon(iconName, 'randomCard-starIcon') : null, text]));
            }
            miscItem(item.Kind === 'Series' ? t('series') : t('movie'));
            if (item.Year) {
                miscItem(String(item.Year));
            }
            if (item.CommunityRating) {
                miscItem(Number(item.CommunityRating).toFixed(1), 'star');
            }
            if (item.Played) {
                miscItem(t('played'));
            }

            var reasons = el('div', { className: 'itemDetailsGroup randomCard-reasons' });
            function reason(label, values) {
                if (values && values.length) {
                    reasons.appendChild(el('div', { className: 'detailsGroupItem randomCard-reason' }, [
                        el('div', { className: 'label', text: label }),
                        el('div', { className: 'content', text: values.slice(0, 5).join(', ') })
                    ]));
                }
            }
            function note(text) {
                reasons.appendChild(el('div', { className: 'randomCard-reason randomCard-reasonNote', text: text }));
            }
            if (item.IsFallback) {
                note(t('reasonFallback'));
            } else if (item.Mode === 'Random' || item.Mode === 'Genres') {
                reason(t('reasonGenres'), item.SharedGenres);
                note(t('reasonRandom', item.CandidateCount));
            } else {
                reason(t('reasonLinked'), item.LinkedTo);
                reason(t('reasonGenres'), item.SharedGenres);
                reason(t('reasonActors'), item.SharedActors);
                reason(t('reasonDirectors'), item.SharedDirectors);
                reason(t('reasonStudios'), item.SharedStudios);
                reason(t('reasonTags'), item.SharedTags);
            }

            function detailButton(label, iconName, className, onClick) {
                return el('button', {
                    type: 'button',
                    className: 'button-flat detailButton emby-button ' + className,
                    title: label,
                    'aria-label': label,
                    onclick: onClick
                }, [el('div', { className: 'detailButton-content' }, [icon(iconName, 'detailButton-icon')]),
                    el('span', { className: 'randomCard-detailButtonText', text: label })]);
            }

            var backdrop = el('div', { className: 'randomCard-resultBackdrop', 'aria-hidden': 'true' });
            if (item.HasBackdrop) {
                backdrop.style.backgroundImage = 'url("' + imageUrl(item.ItemId, 'Backdrop', 1280) + '")';
            }

            var poster = itemCard({ ItemId: item.ItemId, Name: item.Name, Kind: item.Kind, Year: item.Year, HasPrimary: item.HasPrimary },
                { className: 'randomCard-resultPoster', onClick: openDetails });

            result.appendChild(section(t('suggestion'), [
                el('div', { className: 'randomCard-resultCard', 'data-item-id': item.ItemId }, [
                    backdrop,
                    poster,
                    el('div', { className: 'randomCard-resultInfo' }, [
                        el('h2', { className: 'itemName randomCard-resultTitle', text: item.Name }),
                        misc,
                        item.Genres && item.Genres.length ? el('div', { className: 'itemMiscInfo randomCard-resultGenres', text: item.Genres.join(', ') }) : null,
                        el('div', { className: 'mainDetailButtons randomCard-resultActions' }, [
                            detailButton(t('openDetails'), 'info_outline', 'randomCard-open', function () { openDetails(item); }),
                            detailButton(t('another'), 'shuffle', 'randomCard-another', function () {
                                if (page.lastRequest) {
                                    suggest(page.lastRequest, true);
                                }
                            })
                        ]),
                        item.Overview ? el('p', { className: 'overview randomCard-resultOverview', text: item.Overview }) : null,
                        reasons
                    ])
                ])
            ], 'randomCard-resultSection'));
            if (result.scrollIntoView && result.getBoundingClientRect().top > window.innerHeight * 0.6) {
                result.scrollIntoView({ behavior: 'smooth', block: 'start' });
            }
        }

        // ---------------------------------------------------------- genres

        function buildGenresPanel(panel) {
            panel.appendChild(section(t('tabGenres'), [
                el('p', { className: 'fieldDescription', text: t('genresHelp') }),
                el('div', { className: 'randomCard-matchAll' }, [
                    checkbox('randomCardMatchAll', t('matchAllGenres'), false),
                    el('div', { className: 'fieldDescription randomCard-matchAllHelp', text: t('matchAllGenresHelp') })
                ]),
                el('div', { className: 'checkboxList randomCard-genres' }),
                button(t('findGenres'), 'raised button-submit randomCard-go', function () {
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
                }, { 'data-action': 'genres' }, 'search')
            ]));
        }

        function loadGenres() {
            var holder = root.querySelector('.randomCard-genres');
            if (!holder) {
                return;
            }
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
                    holder.appendChild(el('p', { className: 'fieldDescription randomCard-message', text: t('noGenres') }));
                    return;
                }
                genres.forEach(function (genre, index) {
                    var count = kind === 'Movie' ? genre.MovieCount : kind === 'Series' ? genre.SeriesCount : genre.MovieCount + genre.SeriesCount;
                    var item = checkbox('randomCardGenre' + index, genre.Name, !!page.selectedGenres[genre.Name], { 'data-genre': genre.Name });
                    item.classList.add('randomCard-genre');
                    item.querySelector('.checkboxLabel').appendChild(el('span', { className: 'secondaryText randomCard-count', text: ' (' + count + ')' }));
                    item.querySelector('input').addEventListener('change', function (e) {
                        page.selectedGenres[genre.Name] = e.target.checked;
                    });
                    holder.appendChild(item);
                });
            }).catch(function () {
                holder.innerHTML = '';
                holder.appendChild(el('p', { className: 'fieldDescription randomCard-message randomCard-error', text: t('error') }));
            });
        }

        // --------------------------------------------------------- similar

        function buildSimilarPanel(panel) {
            var results = el('div', { className: 'itemsContainer vertical-wrap randomCard-searchResults' });
            var selected = el('div', { className: 'itemsContainer vertical-wrap randomCard-seeds' });
            var selectedSection = section(t('selectedTitles'), [selected], 'randomCard-seedsSection hide');
            var timer = null;
            var input = el('input', {
                type: 'search',
                id: 'randomCardSearch',
                className: 'emby-input randomCard-search',
                placeholder: t('searchPlaceholder'),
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
                        results.appendChild(el('p', { className: 'fieldDescription randomCard-message', text: t('noSearchResult') }));
                        return;
                    }
                    items.slice(0, 12).forEach(function (item) {
                        results.appendChild(itemCard(item, {
                            className: 'randomCard-searchResult',
                            overlayIcon: 'add',
                            overlayTitle: t('add'),
                            onClick: addSeed
                        }));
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
                selectedSection.classList.toggle('hide', !page.seeds.length);
                page.seeds.forEach(function (item) {
                    selected.appendChild(itemCard(item, {
                        className: 'randomCard-seed',
                        overlayIcon: 'close',
                        overlayTitle: t('remove'),
                        onClick: function () {
                            page.seeds = page.seeds.filter(function (s) { return s.ItemId !== item.ItemId; });
                            renderSeeds();
                        }
                    }));
                });
            }

            panel.appendChild(section(t('tabSimilar'), [
                el('p', { className: 'fieldDescription', text: t('similarHelp') }),
                el('div', { className: 'inputContainer randomCard-searchContainer' }, [
                    el('label', { className: 'inputLabel inputLabelUnfocused', 'for': 'randomCardSearch', text: t('searchLabel') }),
                    input
                ]),
                results
            ]));
            panel.appendChild(selectedSection);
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
            }, { 'data-action': 'similar' }, 'search'));
        }

        // ----------------------------------------------------- recommended

        function buildRecommendedPanel(panel) {
            panel.appendChild(section(t('tabRecommended'), [
                el('p', { className: 'fieldDescription', text: t('recommendedHelp') }),
                el('div', { className: 'randomCard-actions' }, [
                    button(t('recommendMovie'), 'raised button-submit randomCard-go', function () {
                        suggest({ Mode: 'Recommended', Kind: 'Movie' });
                    }, { 'data-action': 'recommend-movie' }, 'movie'),
                    button(t('recommendSeries'), 'raised button-submit randomCard-go', function () {
                        suggest({ Mode: 'Recommended', Kind: 'Series' });
                    }, { 'data-action': 'recommend-series' }, 'tv')
                ])
            ]));
        }

        // ---------------------------------------------------------- random

        function buildRandomPanel(panel) {
            panel.appendChild(section(t('tabRandom'), [
                el('p', { className: 'fieldDescription', text: t('randomHelp') }),
                button(t('randomButton'), 'raised button-submit randomCard-go', function () {
                    suggest({ Mode: 'Random', Kind: page.kind });
                }, { 'data-action': 'random' }, 'shuffle')
            ]));
        }
    }

    // ------------------------------------------------------------------ boot

    function start() {
        document.addEventListener('click', onDocumentClick, true);
        document.addEventListener('viewshow', checkNavigation, true);
        window.addEventListener('popstate', checkNavigation);
        var observer = new MutationObserver(function (mutations) {
            checkNavigation();
            for (var i = 0; i < mutations.length; i++) {
                if (mutations[i].addedNodes && mutations[i].addedNodes.length) {
                    scheduleRefresh();
                    return;
                }
            }
        });
        observer.observe(document.body, { childList: true, subtree: true });
        window.addEventListener('hashchange', scheduleRefresh);
        window.addEventListener('resize', function () {
            requestAnimationFrame(syncCards);
        });
        // Themes (custom CSS of the branding settings) can be loaded after the card was added.
        new MutationObserver(function () {
            requestAnimationFrame(syncCards);
        }).observe(document.head, { childList: true });
        document.addEventListener('load', function (e) {
            if (e.target && e.target.tagName === 'LINK') {
                requestAnimationFrame(syncCards);
            }
        }, true);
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
