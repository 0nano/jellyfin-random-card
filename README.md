# Random Card pour Jellyfin

Extension Jellyfin **12.x** (testée sur 12.4) qui ajoute une carte **« Aléatoire »** dans la section
**Mes médias** de la page d'accueil. Un clic sur la carte ouvre une page qui aide à trouver un film ou
une série présents sur le serveur :

| Mode | Fonctionnement |
| --- | --- |
| **Par genres** | Choix d'un ou plusieurs genres (ceux activés dans les paramètres de l'extension, alimentés par les métadonnées des films et séries), avec l'option « tous les genres » ou « au moins un ». |
| **Selon mes coups de cœur** | Sélection de films/séries que l'on a aimés ; le résultat est lié par les **genres**, **acteurs**, **réalisateurs**, **sociétés de production** et **thématiques** (tags). Les raisons du lien sont affichées. |
| **Pour moi** | Recommandation à partir de l'**historique de visionnage** de l'utilisateur (récence, favoris, nombre de lectures), un bouton pour un film et un pour une série. |
| **100 % aléatoire** | Tirage sans aucun critère. |

Options communes : films / séries / les deux, exclure les titres déjà vus, « Un autre » pour relancer
sans retomber sur les mêmes titres, « Voir la fiche » pour ouvrir la page détail Jellyfin.

![Accueil](docs/screenshots/vanilla-home.png)

| Page de recherche | Mode « coups de cœur » | Paramètres |
| --- | --- | --- |
| ![](docs/screenshots/vanilla-genres.png) | ![](docs/screenshots/vanilla-similar.png) | ![](docs/screenshots/vanilla-settings.png) |

| Avec Home Screen Sections | Avec un thème (règles type ElegantFin) | Vue « boutons » de Mes médias | Mobile |
| --- | --- | --- | --- |
| ![](docs/screenshots/hss-home.png) | ![](docs/screenshots/vanilla-home-theme.png) | ![](docs/screenshots/vanilla-home-library-buttons.png) | ![](docs/screenshots/vanilla-mobile-page.png) |

## Paramètres (Tableau de bord › Extensions › Random Card)

- **Carte** : activée ou non, affichage *texte*, *logo* ou *texte + logo*, logo *dé* ou *logo du média*,
  texte de la carte, source de l'image (films, séries ou les deux), type d'image (fond, vignette,
  affiche), position (début ou fin de Mes médias).
- **Médiathèques** : médiathèques prises en compte (toutes si aucune cochée), avec le nombre de films,
  séries et genres trouvés ; bouton « Analyser maintenant ». L'analyse est aussi une tâche planifiée
  (*Random Card : analyse des médiathèques*, au démarrage et toutes les 12 h) et est invalidée
  automatiquement quand des médias sont ajoutés, modifiés ou supprimés.
- **Genres** proposés dans le mode « Par genres » (tous si aucun coché).
- **Modes** activables individuellement, exclusion des titres vus par défaut, note minimale.
- **Similarité** : poids des genres, acteurs, réalisateurs, studios et thématiques ; taille du
  groupe de meilleurs candidats dans lequel le résultat est tiré ; profondeur d'historique.
- **Avancé** : injection intégrée du script (voir ci-dessous).

## Une page Jellyfin comme les autres

La page qui s'ouvre au clic suit le modèle des pages de jellyfin-web (Accueil, Films, Séries) : une
`.page.libraryPage` affichée à la place de l'accueil, sous l'en-tête Jellyfin qui reste utilisable,
des onglets `emby-tabs`, des sections `verticalSection` / `sectionTitle`, les contrôles natifs
(`emby-select`, `emby-checkbox`, `emby-input`, `emby-button`), des cartes construites comme celles de
`cardBuilder` (`card portraitCard`, `cardOverlayButton`) et un résultat présenté comme la fiche d'un
média (`itemMiscInfo`, `detailsGroupItem`, `detailButton`). Les thèmes s'y appliquent donc comme
sur le reste de l'interface. Le bouton retour de la page, la touche Échap et le bouton « précédent »
du navigateur ou du téléphone la ferment.

La carte reprend les classes et les attributs (`data-type`, `data-isfolder`) des cartes de
médiathèque voisines et recopie leur format réel : elle garde la même taille que les autres avec un
thème (ElegantFin, etc.), et affiche son texte sur l'image quand le thème masque le nom des
médiathèques.

La page de configuration, son HTML, son CSS et la sauvegarde suivent le
[template officiel](https://github.com/jellyfin/jellyfin-plugin-template)
(`BasePlugin<PluginConfiguration>`, `IHasWebPages`, page `pluginConfigurationPage`,
`ApiClient.getPluginConfiguration` / `updatePluginConfiguration`, classes `emby-*` natives). La carte
réutilise les classes des cartes voisines de Mes médias pour hériter du style du thème.

## Télécommande et clavier (LG webOS, Tizen, Android TV)

Dans la disposition TV de Jellyfin (`layout-tv`, détectée automatiquement sur LG webOS, etc.) :

- la carte « Aléatoire » est un `button.card.show-focus` comme les cartes de médiathèque voisines :
  on l'atteint avec les flèches, elle reçoit **le même cadre de sélection** que les autres et OK
  ouvre la page ;
- dans la page, le focus démarre sur le premier onglet ; onglets, boutons, liste, cases à cocher,
  résultats de recherche, titres aimés et affiche du résultat sont tous navigables aux flèches avec
  le surlignage natif de Jellyfin (`show-focus`, `.card:focus`, `emby-select-focusscale`) ; la touche
  retour ferme la page et rend le focus à la carte ;
- l'en-tête Jellyfin n'étant pas fixe en TV, la page ne garde pas d'espace vide au-dessus du titre,
  et elle est positionnée au-dessus du fond opaque de Jellyfin (sans quoi le titre et les titres de
  section y étaient masqués, d'où des « trous » dans la page).

Au clavier sur ordinateur, les éléments focalisés (carte comprise) ont un contour visible
(`:focus-visible`).

| Carte sélectionnée à la télécommande | Page en disposition TV |
| --- | --- |
| ![](docs/screenshots/tv-card-focused.png) | ![](docs/screenshots/tv-page.png) |

## Sécurité

- Toutes les routes exigent une session Jellyfin, sauf `ClientScript` / `ClientStyle` (fichiers
  statiques, servis avec `X-Content-Type-Options: nosniff`) ; l'analyse des médiathèques est réservée
  aux administrateurs.
- Un utilisateur ne voit **que les médias des médiathèques auxquelles il a accès** (et le contrôle
  parental s'applique) : carte, genres, recherche, suggestions, titres aimés, historique. Quand les
  paramètres limitent l'extension à certaines médiathèques, celles-ci sont croisées avec celles de
  l'utilisateur (Jellyfin ne filtre plus lui-même dans ce cas).
- Tailles des requêtes bornées (genres, titres aimés, titres exclus, terme de recherche) ; valeurs
  d'énumération et nombres invalides refusés (400).
- Le client n'insère jamais de HTML issu du serveur : titres, genres, résumés sont posés en
  `textContent` ; la page de configuration échappe les noms de médiathèques et de genres.

Ces points sont couverts par des tests unitaires (`SecurityTests`) et de rendu (requêtes anonymes ou
avec un faux jeton, utilisateur restreint à une médiathèque, utilisateur non administrateur,
métadonnées contenant du HTML/JavaScript).

## Compatibilité Home Screen Sections / File Transformation

L'extension fonctionne **avec ou sans** [Home Screen Sections](https://github.com/IAmParadox27/jellyfin-plugin-home-sections)
et [File Transformation](https://github.com/IAmParadox27/jellyfin-plugin-file-transformation) :

- **File Transformation présent** : le script client est injecté dans `index.html` via
  `RegisterTransformation` (même clé que Home Screen Sections, pour faire partie du même pipeline).
- **Sans File Transformation** : un middleware intégré injecte la balise `<script>` dans
  `/web/index.html` (désactivable dans les paramètres). Il s'efface automatiquement si File
  Transformation a pris le relais.
- Le script client repère Mes médias dans l'accueil natif (vues *cartes* et *boutons*) comme dans la
  section *My Media* de Home Screen Sections, et observe le DOM pour réapparaître après chaque
  navigation ou rechargement des sections.

## Installation

### Depuis le catalogue Jellyfin (recommandé)

1. Tableau de bord › **Extensions** › **Catalogue** › ⚙ (dépôts) › **+**, puis ajouter :
   - Nom : `Random Card`
   - URL : `https://raw.githubusercontent.com/0nano/jellyfin-random-card/main/manifest.json`
2. Installer **Random Card** depuis le catalogue (catégorie *Général*), puis redémarrer le serveur.

Jellyfin propose ensuite les mises à jour automatiquement à chaque nouvelle version publiée.

### Depuis une release

Télécharger `random-card_<version>.zip` depuis les
[releases GitHub](https://github.com/0nano/jellyfin-random-card/releases) et le décompresser dans
`<dossier de données Jellyfin>/plugins/Random Card_<version>/`, puis redémarrer le serveur.

### Depuis les sources

```bash
dotnet build Jellyfin.Plugin.RandomCard/Jellyfin.Plugin.RandomCard.csproj -c Release
```

Copier `Jellyfin.Plugin.RandomCard/bin/Release/net10.0/Jellyfin.Plugin.RandomCard.dll` dans
`<dossier de données Jellyfin>/plugins/RandomCard/`, puis redémarrer le serveur. Chaque build de la CI
publie aussi le zip de l'extension comme artefact (`random-card-plugin`).

### Prérequis

Jellyfin 12.x (ABI cible `12.4.0.0`), .NET 10 pour compiler.

## API

Toutes les routes sont sous `/RandomCard` et utilisent l'authentification Jellyfin.

| Méthode | Route | Rôle |
| --- | --- | --- |
| GET | `ClientScript`, `ClientStyle` | Script et style du client (anonymes) |
| GET | `Settings` | Réglages utiles au client |
| GET | `CardImage` | Image aléatoire de la carte (204 si aucune) |
| GET | `Genres?kind=` | Genres disponibles avec leur nombre de titres |
| GET | `Search?term=&kind=` | Recherche de titres pour le mode « coups de cœur » |
| POST | `Suggest` | `{ mode, kind, genres, matchAllGenres, seedItemIds, excludePlayed, minCommunityRating, excludeItemIds }` |
| GET / POST | `Library/Summary`, `Library/Analyze` | Analyse des médiathèques (administrateurs) |

## Tests

### Tests unitaires

```bash
dotnet test Jellyfin.Plugin.RandomCard.slnx
```

Moteur de suggestion (filtres, similarité, historique, repli aléatoire), service, injection (injecteur
HTML, callback File Transformation, middleware), conformité au template (build.yaml, ressources
embarquées, chaque paramètre a un champ dans la page, options des listes = enums, sérialisation XML,
routes appelées par le JS = routes du contrôleur), sécurité (autorisations de chaque route, accès
aux médiathèques par utilisateur, limites des requêtes, aucun HTML construit à partir des données).

### Tests de rendu (obligatoires)

Ils démarrent de **vrais serveurs Jellyfin 12.4** dans Docker avec une médiathèque fictive générée
(films et séries avec genres, acteurs, studios, tags, images), puis pilotent Chromium avec Playwright :
présence et style de la carte, ouverture de la page, les quatre modes, paramètres (chargement,
sauvegarde, effet sur la carte), variantes d'affichage, vue *boutons*, anglais, mobile, **TV LG webOS**
(navigation aux flèches, focus visible, espacements) et clavier, **sécurité** — puis le même
scénario avec **Home Screen Sections + File Transformation + Plugin Pages** compilés depuis leurs
sources. Les captures sont écrites dans `tests/render/output/`.

Prérequis : Docker, Node 22+, Python 3 + Pillow, Playwright/Chromium.

```bash
dotnet build Jellyfin.Plugin.RandomCard/Jellyfin.Plugin.RandomCard.csproj -c Release
tests/render/build-thirdparty.sh /tmp/thirdparty 12.4.0     # scénario Home Screen Sections
cd tests/render
npm install --no-save playwright && npx playwright install chromium
THIRDPARTY_DIR=/tmp/thirdparty npm test
```

Variables : `RANDOM_CARD_DLL`, `THIRDPARTY_DIR` (sans elle, le scénario HSS est ignoré),
`JELLYFIN_IMAGE` (défaut `jellyfin/jellyfin:12.4`), `RENDER_WORK_DIR`.

Un troisième scénario (`catalog.test.mjs`) vérifie la chaîne de publication : il génère des paquets
et un `manifest.json` avec `scripts/release.py` (versions publiées dans le désordre), les sert à un vrai
Jellyfin 12.4, qui doit les lister de la plus récente à la plus ancienne, installer la plus récente
depuis le catalogue et la charger après redémarrage. Les tests du script lui-même :
`python3 -m unittest discover -s scripts`.

## Intégration continue et publication

- **CI** (`.github/workflows/ci.yaml`) — à chaque push et pull request : compilation (analyseurs en
  erreur), tests du script de release, tests unitaires, tests de rendu ; publie le zip de l'extension,
  les résultats et les captures en artefacts.
- **Release** (`.github/workflows/release.yaml`) — déclenchée par un tag `vX.Y.Z` ou à la main
  (*Actions › Release › Run workflow*, avec la version et des notes facultatives) :
  1. relance toute la CI ;
  2. compile l'extension avec ce numéro de version ;
  3. crée la release GitHub avec `random-card_X.Y.Z.0.zip` (DLL + `meta.json`) ;
  4. ajoute la version à [`manifest.json`](manifest.json) sur la branche par défaut (version,
     notes, ABI cible, URL du zip, somme MD5, date). Les versions y sont **triées de la plus récente
     à la plus ancienne** ; republier une version la remplace.

  Notes de version : celles saisies à la main, sinon le message du tag annoté, sinon la liste des
  commits depuis la version précédente.

  ```bash
  git tag -a v1.1.0 -m "Nouveautés de la 1.1.0" && git push origin v1.1.0
  ```

  Le workflow pousse `manifest.json` sur la branche par défaut avec le `GITHUB_TOKEN` : si cette
  branche est protégée, autoriser GitHub Actions à y pousser.

## Licence

GPL-3.0, comme le template d'extension Jellyfin.
