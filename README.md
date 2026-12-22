# ActionRing (.NET 8 / WPF)

Clone léger et personnalisable de l'Actions Ring fonctionnant dans la zone de notification Windows.

## Fonctionnalités
- Menu radial déclenché au curseur par bouton souris (XButton1, XButton2, molette) ou raccourci clavier personnalisé.
- Éditeur visuel drag & drop (barre latérale -> bulle ou étiquette, échange bulle <-> bulle, double-clic pour éditer).
- Nombre de bulles réglable de 3 à 12, rayon, taille, opacité, bordures, couleurs et 4 thèmes prédéfinis.
- Plugins JSON dans plugins\ (Outlook, Word, Excel, Navigateurs, Retouche photo) avec détection automatique de la fenêtre active.

## Compilation / Exécution

    dotnet build
    dotnet run

## Version portable autonome (.exe unique)

    dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o .\publish

## Créer un plugin personnalisé
Ajoutez un fichier mon_app.json dans le dossier plugins\ (ou utilisez le formulaire dans l'onglet Plugins) :

    {
      "id": "vscode",
      "name": "VS Code",
      "version": "1.0",
      "description": "Raccourcis Visual Studio Code",
      "author": "Moi",
      "processNames": ["Code"],
      "enabled": true,
      "actions": [
        { "label": "Palette", "icon": "⌘", "actionType": "hotkey", "value": "CTRL+SHIFT+P" },
        { "label": "Terminal", "icon": ">_", "actionType": "hotkey", "value": "CTRL+SHIFT+U" }
      ]
    }

## Historique des versions

<!-- CHANGELOG_START -->
- **v1.3.0** (2026-12-22) — Ajout de la recherche rapide d'actions et du raccourci Couper
  - Bibliothèque d'actions : ajout d'une barre de recherche en temps réel (TxtActionSearch) avec bouton de réinitialisation (✕) et filtrage automatique des catégories
  - Raccourcis : ajout de l'action Couper (CTRL+X, icône ciseaux) entre Copier et Coller dans ActionCatalog, PluginService et SettingsWindow
  - Mise à jour : ajout du bouton ⟳ MàJ dans la barre supérieure pour vérifier les nouvelles versions sur GitHub (avec encodage Unicode sécurisé pour les accents)
- **v1.2.0** (2026-12-22) — Mise à jour v1.2.0
- **v1.1.0** (2026-12-22) — Mise à jour plugins, gestion et étiquette au survol
  - Plugins : ajout des boutons Dupliquer et Supprimer dans l'onglet Plugins
  - Plugins intégrés : ajout de nouvelles actions dans Navigateurs (zooms 50%-200%, nouveau groupe d'onglets) et Excel (RECHERCHEV, RECHERCHEX, formules et mise en forme)
  - Overlay radial : fond uni sombre opaque et centrage fixe de l'étiquette au-dessus de l'anneau
- **v1.0.4** (2026-12-21) — Mise à jour v1.0.4
- **v1.0.3** (2026-12-21) — Mise à jour v1.0.3
- **v1.0.2** (2026-12-21) — Mise à jour v1.0.2
- **v1.0.1** (2026-12-21) — Mise à jour v1.0.1
- **v1.0.0** (2026-12-21) — Mise à jour v1.0.0









