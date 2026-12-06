INTERACTIVE ASSEMBLY AR - Boite de vitesses manuelle
====================================================

Projet 9 - Modelisation 3D et Realite Augmentee (ISG, 2026/2027)
Realise par : Nacim Rached et Seifeddin Rezeg


1. Description
--------------
Application Android de realite augmentee. Quand on vise l'affiche
(Image Target) avec le telephone, une boite de vitesses manuelle en 3D
apparait. On peut l'observer, la demonter, la remonter etape par etape
et s'entrainer a la remonter dans le bon ordre (mode exercice).


2. Outils utilises
------------------
- Unity 6 (6000.3.7f1), Built-in Render Pipeline
- Vuforia Engine 11.4.4
- C#
- Blender 5.3
- Android 10 minimum (API 29)


3. Contenu du dossier
---------------------
Unity_Project/        projet Unity (ouvrir ce dossier dans Unity Hub)
Blender/              modele Blender (.blend) et script de modelisation
Vuforia/
  ImageTargets/       affiche cible (.jpg et .pdf a imprimer en A4)
  TargetDatabase/     base Vuforia telechargee (.unitypackage)
APK/                  Application_AR.apk
Documentation/        Rapport.pdf (avec en annexe la documentation de la cible),
                      Manuel_Utilisateur.pdf, README.txt
Tests/                Tests.pdf (reconnaissance, interactions, Android)
Presentation/         Soutenance.pdf


4. Installer l'application
--------------------------
1. Copier APK/Application_AR.apk sur un telephone Android 10 ou plus.
2. Ouvrir le fichier et autoriser l'installation d'applications inconnues.
3. Lancer "Interactive Assembly AR" et autoriser la camera.
4. Imprimer Vuforia/ImageTargets/Cible_BoiteDeVitesses.pdf en A4 (taille reelle).
5. Appuyer sur "Demarrer la realite augmentee" et viser l'affiche
   a environ 30 cm.


5. Ouvrir et compiler le projet
-------------------------------
1. Unity Hub > Add > Add project from disk > choisir Unity_Project.
2. Ouvrir avec Unity 6000.3.7f1 (module Android installe).
3. Window > Vuforia Configuration : verifier la cle de licence.
4. Menu "Interactive Assembly AR" :
   1. Configurer le projet Android
   2. Construire les scenes (attention : recree les 3 scenes)
   3. Generer l'APK  -> APK/Application_AR.apk

Remarque : le dossier Library n'est pas fourni, Unity le recree a
l'ouverture du projet (cela peut prendre quelques minutes).


6. Scenes
---------
MenuPrincipal   menu de depart
SceneAR         camera Vuforia, cible et boite de vitesses
APropos         mode d'emploi


7. Scripts principaux (Assets/Scripts)
--------------------------------------
TargetManager.cs       detection de la cible Vuforia
GearboxPart.cs         informations et deplacement de chaque piece
AssemblyController.cs  eclater, assembler, mode guide
TouchInteraction.cs    gestes tactiles (selection, deplacement, rotation, zoom)
ExerciseManager.cs     mode exercice
GearboxSimulator.cs    passage des vitesses
UIManager.cs           interface
SceneLoader.cs         navigation entre les scenes
