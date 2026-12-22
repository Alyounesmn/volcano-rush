r"""Volcano Rush - makes the release zip from build_optimized (v4.2).
Usage (from C:\ESI\Volcano_Rush): python recovered/ExportedProject/Tools/make_release_zip.py build_optimized Volcano_Rush_v4.2_Windows.zip
The real Players.json (profiles with plain-text passwords) is NOT shipped: an empty one ({}) is added,
because LogIn reads the file without checking it exists. Logs are skipped. A LISEZ-MOI.txt is added."""
import os, sys, zipfile, time
src, out = sys.argv[1], sys.argv[2]
readme = """VOLCANO RUSH v4.2 (Windows)

Lancer : double-clic sur Volcano.exe (dossier dezippe en entier).
Jeu de plateau 3D : des, quiz par domaine, side quests, 4 heros, local (1 a 4 joueurs) ou en ligne (PLAY > Online, code de salle).
En ligne : tous les joueurs doivent avoir la meme version du jeu. T = chat de la salle.
Touches utiles : F10 = qualite graphique (Low a Ultra), Espace / Echap = passer une cinematique.
L'intro est jouee au premier lancement ; bouton WATCH INTRO dans le menu pour la revoir.
Profils : Players.json (vide au depart, cree par le jeu).
Configuration conseillee : Windows 10/11 64 bits, 4 Go de RAM, carte graphique integree recente (Iris Xe ou mieux).
"""
t=time.time(); n=0
with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED, compresslevel=6) as z:
    for root, dirs, files in os.walk(src):
        for f in files:
            p = os.path.join(root, f); rel = os.path.relpath(p, src)
            if rel == "Players.json" or f.endswith(".log"): continue
            z.write(p, "Volcano_Rush/" + rel.replace(os.sep, "/")); n += 1
    z.writestr("Volcano_Rush/Players.json", "{}\n")
    z.writestr("Volcano_Rush/LISEZ-MOI.txt", readme)
print(n + 2, "files,", round(os.path.getsize(out)/2**20), "MB,", round(time.time()-t), "s")
