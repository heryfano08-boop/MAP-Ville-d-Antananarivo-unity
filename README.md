# Antananarivo procédural — Unity URP

Base de scène de conduite générée à l’exécution : relief latéritique multi-échelle, quartier urbain procédural, route, lac avec réflexion planaire, voiture pilotable, caméra cinématique et ambiance de fin de journée. Projet ciblé sur Unity 2022.3 LTS et URP 14, avec Android comme cible mobile.

## Démarrage

1. Ouvrir ce dépôt avec Unity **2022.3 LTS** et laisser Package Manager installer URP.
2. Créer un asset URP via **Assets > Create > Rendering > URP > Pipeline Asset (Forward Renderer)** puis l’assigner dans **Project Settings > Graphics** et dans **Project Settings > Quality**.
3. Activer **Post-processing** sur l’asset Renderer URP. Pour l’occlusion ambiante d’écran, ajouter **Screen Space Ambient Occlusion** dans la liste Renderer Features et choisir une qualité adaptée au mobile.
4. Choisir **Tools > Antananarivo > Create demo scene**, puis lancer Play. La scène est sauvegardée dans `Assets/Antananarivo/AntananarivoDemo.unity`.
5. Pour les reflets d’environnement, déposer un Cubemap HDRI de coucher de soleil dans le champ `Sunset Hdri` du composant `AntananarivoSceneBuilder`. Sans Cubemap, le générateur utilise l’éclairage ambiant et la brume de fin de journée.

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
- `Shaders/` contient les matériaux d’eau réfléchissante déformée par les vagues, de feuillage rétroéclairé et d’occlusion de contact. L’eau actualise une caméra miroir à fréquence réduite pour limiter le coût sur Android.

Les shaders, volumes et rendu des ombres nécessitent un asset URP actif avec post-traitement. La génération est volontairement procédurale et déterministe par `seed`; elle fournit un socle de scène jouable, pas une reconstruction cadastrale ni des modèles OBJ/MTL photogrammétriques. Les textures de détail sont synthétisées en mémoire; aucun contenu tiers n’est embarqué.
