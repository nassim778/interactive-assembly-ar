# Interactive Assembly AR - Boîte de vitesses manuelle

Projet 9 - Modélisation 3D et Réalité Augmentée (ISG, 2026/2027)
Réalisé par : Nacim Rached et Seifeddin Rezeg
Enseignant : Riadh Harizi

Application Android de réalité augmentée : quand on vise l'affiche avec le téléphone, une boîte de vitesses
manuelle en 3D apparaît. On peut l'observer, la démonter, la remonter étape par étape et s'entraîner à la
remonter dans le bon ordre.

![Boîte de vitesses](Documentation/Rendus/01_assemblee.png)

## Outils

Unity 6 (6000.3.7f1) - Vuforia Engine 11.4.4 - C# - Blender 5.3 - Android 10 minimum

## Contenu

| Dossier | Contenu |
|---|---|
| `Unity_Project/` | Projet Unity |
| `Blender/` | Modèle Blender et script de modélisation |
| `Vuforia/` | Affiche cible et base Vuforia |
| `APK/` | `Application_AR.apk` |
| `Documentation/` | Rapport (avec la documentation de la cible en annexe), manuel utilisateur, README |
| `Tests/` | Tests.pdf : reconnaissance, interactions et Android |
| `Presentation/` | Support de soutenance |

## Installer l'application

1. Copier `APK/Application_AR.apk` sur un téléphone Android 10 ou plus et l'installer.
2. Imprimer `Vuforia/ImageTargets/Cible_BoiteDeVitesses.pdf` en A4.
3. Lancer l'application, appuyer sur « Démarrer la réalité augmentée » et viser l'affiche.

## Ouvrir le projet

1. Cloner avec Git LFS (le paquet Vuforia et l'APK sont stockés avec LFS).
2. Unity Hub > Add > choisir `Unity_Project`, ouvrir avec Unity 6000.3.7f1.
3. La clé de licence Vuforia n'est pas dans le dépôt : la coller dans `Window > Vuforia Configuration > App License Key`.
4. Menu « Interactive Assembly AR » : 1. Configurer le projet Android, 2. Construire les scènes, 3. Générer l'APK.
