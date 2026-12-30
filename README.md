# Antananarivo procédural — Unity URP

Base de scène de conduite générée à l’exécution : relief latéritique multi-échelle, quartier urbain procédural, route, lac avec réflexion planaire, voiture pilotable, caméra cinématique et ambiance de fin de journée. Un modèle OBJ/MTL avec textures TGA est également fourni. Projet ciblé sur Unity 2022.3 LTS et URP 14, avec Android comme cible mobile.

## Démarrage

1. Ouvrir ce dépôt avec Unity **2022.3 LTS** et laisser Package Manager installer URP.
2. Choisir **Tools > Antananarivo > Create demo scene**. La commande crée/assigne un renderer URP Forward avec SSAO et faisceaux screen-space, puis sauvegarde la scène dans `Assets/Antananarivo/AntananarivoDemo.unity`. Pour garder une scène existante, choisir **Setup URP renderer**.
3. Si un autre pipeline URP est déjà assigné, activer **Post-processing** sur son renderer puis y ajouter **Screen Space Ambient Occlusion** et `AntananarivoVolumetricShaftsFeature`.
4. Lancer Play. Un Cubemap de coucher de soleil est généré en mémoire par l’API native Unity; aucun asset HDRI externe n’est requis. On peut le remplacer en déposant son propre Cubemap dans le champ `Sunset Hdri` du composant `AntananarivoSceneBuilder`.
5. Pour inspecter le modèle importé, choisir **Tools > Antananarivo > Create static OBJ preview**.

## Modèle OBJ/MTL et textures

`Assets/Antananarivo/Models/AntananarivoProceduralMap.obj` est un bloc de ville statique avec son MTL et ses cartes TGA (albedo et normales pour le terrain, le bitume, la roche et l’écorce). On peut l’importer directement dans Unity ou un logiciel 3D. Pour régénérer les fichiers avec Python 3 standard, depuis la racine :

```sh
python Tools/generate_obj_assets.py
```

Le générateur accepte `--seed`, `--buildings`, `--trees`, `--resolution` et `--texture-size`. Il ne nécessite ni UnityPy ni dépendances Python.

## Commandes

- **PC** : `W`/`↑` accélérer, `S`/`↓` freiner, flèches ou axe horizontal pour tourner.
- **Android** : toucher le côté gauche pour diriger; toucher en bas à droite pour accélérer et en bas à gauche pour freiner.
- La caméra passe du suivi arrière au capot/à la roue lors des virages et à la vue aérienne pendant un saut. `AntananarivoCameraRig` expose les paramètres de ressort, de champ de vision et de secousse.

## Contenu

- `Runtime/AntananarivoSceneBuilder.cs` construit le terrain sans grandes surfaces planes, les bâtiments, les arbres, les rochers, la route, l’eau, le soleil bas, la brume et la voiture.
- `Runtime/AntananarivoDriveController.cs` gère accélération/freinage amortis, ressorts et amortisseurs par roue, roulis induit, glisse arrière, particules de poussière et ralenti en l’air.
- `Runtime/AntananarivoCameraRig.cs` gère le suivi à ressort, quatre cadrages, changements de plan déclenchés par les virages/sauts, le FOV progressif et un léger tremblement lissé.
- `Runtime/EngineAudioSynth.cs` synthétise un moteur à deux oscillateurs et bruit filtré sur un `AudioSource` spatialisé.
- `Runtime/AntananarivoCinematicVolume.cs` crée l’étalonnage froid/chaud, le halo, le vignettage, la profondeur de champ et le flou de mouvement URP.
- `Runtime/AntananarivoVolumetricShaftsFeature.cs` et `Shaders/VolumetricShafts.shader` ajoutent un effet de faisceaux screen-space, masqué par la profondeur de la scène.
- `Shaders/` contient les matériaux d’eau réfléchissante déformée par les vagues, de feuillage rétroéclairé et d’occlusion de contact. L’eau actualise une caméra miroir à fréquence réduite pour limiter le coût sur Android.
- `Tools/generate_obj_assets.py` régénère le modèle statique et les textures sans dépendances externes; `Tools/tests/` vérifie les indices, normales et liens MTL.

Les shaders, volumes, ombres et effets caméra nécessitent un asset URP actif avec post-traitement et les Renderer Features indiquées. Le Cubemap de secours est un environnement synthétique généré en mémoire; il ne remplace pas un HDRI photographique. Le faisceau est une approximation screen-space utilisant les couleurs et la profondeur, pas un rendu volumétrique physique. Le flou actuellement appliqué est celui du volume URP, pas une accumulation multi-instant avec séparation du véhicule et du décor. Le bloc OBJ est volontairement procédural et déterministe par `seed`, pas une reconstruction cadastrale d’Antananarivo; l’accès aux sources de données cartographiques externes n’est pas disponible dans cet environnement. Des ombres de contact sont aussi générées dans la scène.

Vérifier le générateur avec `cd Tools && python -m unittest discover -s tests -v`. Aucun contenu tiers ni dépendance Python n’est embarqué.
