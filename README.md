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

| Avec Home Screen Sections | Vue « boutons » de Mes médias | Mobile |
| --- | --- | --- |
| ![](docs/screenshots/hss-home.png) | ![](docs/screenshots/vanilla-home-library-buttons.png) | ![](docs/screenshots/vanilla-mobile-page.png) |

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

La page de configuration, son HTML, son CSS et la sauvegarde suivent le
[template officiel](https://github.com/jellyfin/jellyfin-plugin-template)
(`BasePlugin<PluginConfiguration>`, `IHasWebPages`, page `pluginConfigurationPage`,
`ApiClient.getPluginConfiguration` / `updatePluginConfiguration`, classes `emby-*` natives). La carte
réutilise les classes des cartes voisines de Mes médias pour hériter du style du thème.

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

### Depuis les sources

```bash
dotnet build Jellyfin.Plugin.RandomCard/Jellyfin.Plugin.RandomCard.csproj -c Release
```

Copier `Jellyfin.Plugin.RandomCard/bin/Release/net10.0/Jellyfin.Plugin.RandomCard.dll` dans
`<dossier de données Jellyfin>/plugins/RandomCard/`, puis redémarrer le serveur. Le binaire est aussi
publié comme artefact par la CI.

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
routes appelées par le JS = routes du contrôleur).

### Tests de rendu (obligatoires)

Ils démarrent de **vrais serveurs Jellyfin 12.4** dans Docker avec une médiathèque fictive générée
(films et séries avec genres, acteurs, studios, tags, images), puis pilotent Chromium avec Playwright :
présence et style de la carte, ouverture de la page, les quatre modes, paramètres (chargement,
sauvegarde, effet sur la carte), variantes d'affichage, vue *boutons*, anglais, mobile — puis le même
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

La CI (`.github/workflows/ci.yaml`) exécute la compilation, les tests unitaires et les tests de rendu,
et publie les captures en artefact.

## Licence

GPL-3.0, comme le template d'extension Jellyfin.
