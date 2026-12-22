# Volcano Rush – Multijoueur en ligne

Le jeu propose maintenant deux façons de jouer à plusieurs :

- **Multijoueur local** : comme avant, de 1 à 4 joueurs sur le même PC. Rien n'a changé.
- **Multijoueur en ligne** : de 2 à 4 joueurs, chacun sur son propre ordinateur, via Internet ou le réseau local.

## 1. Jouer en ligne (côté joueurs)

1. Lancer `Volcano.exe`, cliquer sur **PLAY**, puis sur **ONLINE MULTIPLAYER**.
2. Taper son nom.
   - Si ce nom est un profil local (`Players.json`), donner son mot de passe : l'Elo gagné sera enregistré.
   - Sinon, on joue en invité (Elo 1000, rien n'est enregistré).
3. Choisir son personnage : Knight, Witch, Jester ou Werewolf.
4. Créer ou rejoindre une salle :
   - **L'hôte** clique sur **CREATE A ROOM**. Un code de 6 lettres s'affiche, par exemple `K7PQ2M`. Le bouton **Copy** le copie, il suffit de l'envoyer aux amis.
   - **Les autres** tapent le code dans **Room code**, puis cliquent sur **JOIN**.
5. Dans la salle, tout le monde voit les joueurs et leurs personnages. Un personnage déjà pris est grisé.
   L'hôte choisit le mode (Classic, Rush, Nightmare), puis clique sur **START THE GAME** (2 joueurs au minimum).

Pendant la partie :
- seul le joueur dont c'est le tour peut cliquer. Les autres voient la même chose en direct (« Bob is playing… ») ;
- un panneau en haut à droite indique le code de la salle, le ping et les joueurs. La couleur du point donne leur état : vert = connecté, jaune = en train de rattraper la partie, rouge = absent ;
- le bouton **Leave online game** permet de quitter. Les autres continuent et les tours du joueur parti sont passés.

### Chat de la salle (v4.2)
- **Dans la salle d'attente** : panneau **Chat** à droite. Cliquer dans le champ, taper, **Entrée** pour envoyer.
- **Pendant la partie** : bouton **Chat [T]** en bas à gauche (ou touche **T**). Les nouveaux messages s'affichent 7 s, et le bouton indique le nombre de messages non lus. **Échap** ferme le panneau. Il se replie tout seul quand ton quiz ou ton mini-jeu commence.
- 200 caractères au maximum par message et 5 messages par 5 s. Un joueur qui arrive ou revient reçoit les 30 derniers messages.
- Les messages ne sont ni enregistrés sur disque ni écrits dans les logs : ils disparaissent avec la salle.
- Pendant la frappe, les raccourcis du jeu et des mini-jeux sont ignorés.
- Le relais doit être à jour (`npx wrangler deploy`), sinon le jeu affiche « This server is too old for the chat ».

### Déconnexions
| Situation | Ce qui se passe |
|---|---|
| Coupure courte (Wi-Fi…) | Le jeu se reconnecte tout seul toutes les 2 s. Les actions manquées sont renvoyées par le serveur, rien n'est perdu. |
| Un joueur est absent quand son tour arrive | L'hôte passe son tour au bout de 2 s (« Bob is away: turn skipped »). |
| Un joueur part en plein tour | Au bout de 3 s, l'hôte termine ce tour à sa place (« Alice finishes the turn of Bob »). |
| L'hôte part | Le joueur connecté suivant devient l'hôte automatiquement. |
| Le jeu a planté ou a été fermé | Relancer le jeu, puis PLAY > ONLINE > **RESUME GAME XXXX**. Le jeu rejoue toute la partie en accéléré, puis on reprend sa place. |
| Un joueur ne fait rien | Les dés se lancent seuls après 60 s, le chemin se choisit après 30 s. Le quiz a déjà son propre timer. |

## 2. Le serveur : solution choisie et hébergement gratuit

### Comparaison
| Solution | Gratuit ? | Limites gratuites | Pour Volcano Rush |
|---|---|---|---|
| **Cloudflare Workers + Durable Objects** (choisie) | Oui, plan Free **sans carte bancaire** | 100 000 requêtes par jour (un message WebSocket compte pour 1/20 de requête, donc environ 2 millions de messages par jour) et 13 000 Go·s de calcul par jour (environ 28 h de salle active par jour) | Serveur toujours en ligne, rien à louer, une salle = un « Durable Object ». Une partie de 30 min utilise environ 1 000 messages. |
| Unity Relay + Lobby (UGS) | Oui jusqu'à 50 CCU en moyenne mensuelle | Bande passante limitée ; il faut un compte Unity et lier le projet au Cloud Dashboard | Demande d'ajouter Netcode for GameObjects ou Unity Transport, et de réécrire les prefabs en NetworkObjects. Or ce projet a été reconstruit avec AssetRipper : trop risqué. Le relais est aussi coupé quand l'hôte part. |
| Netcode for GameObjects seul | Oui | Il faut un serveur ou un relais | Même problème de réécriture ; pas d'hébergement inclus. |
| Render / Koyeb (Node.js gratuit) | Oui | Le service s'endort après 15 min sans trafic (réveil d'environ 50 s) ; quotas d'heures | Possible avec `server-node.js`, mais lent au réveil. |
| Oracle Cloud « Always Free » (VPS) | Oui | Carte bancaire demandée à l'inscription | Fonctionne, mais configuration réseau plus compliquée. |
| Fly.io, Railway, Heroku | Non (plus de plan gratuit permanent) | – | Rejeté. |

**Choix : un petit relais WebSocket maison** (`Server/`). La même logique de salle (`room.js`) tourne :
- sur **Cloudflare Workers** (`worker.js`), gratuit et disponible en permanence : c'est le « serveur dédié gratuit » ;
- ou avec **Node.js** (`server-node.js`), pour jouer en réseau local ou pour tester.

Le serveur ne connaît pas les règles du jeu. Il gère les salles (code, 4 joueurs au maximum, hôte, présence), numérote les actions et les renvoie à tout le monde dans le même ordre. Il garde aussi la liste des actions, ce qui permet les reconnexions.

### Serveur déjà déployé
Le relais tourne **déjà** sur Cloudflare (plan gratuit), déployé le 11/12/2026 :

**`wss://volcano-rush-relay.volcano-rush-relay.workers.dev`**

C'est l'adresse par défaut du jeu (`Volcano_Data/StreamingAssets/online_server.txt`) : les joueurs n'ont rien à configurer.
Vérifier qu'il marche : ouvrir https://volcano-rush-relay.volcano-rush-relay.workers.dev dans un navigateur,
la page doit afficher « Volcano Rush relay OK ». Tableau de bord : Cloudflare > Workers & Pages > `volcano-rush-relay`.

### Redéployer, ou déployer sur un autre compte (environ 5 min)
Prérequis : Node.js et un compte Cloudflare gratuit (https://dash.cloudflare.com/sign-up, sans carte bancaire).

```
cd Server
npm install
npx wrangler login          (ouvre le navigateur : accepter)
npx wrangler deploy
```
Wrangler affiche une adresse, par exemple `https://volcano-rush-relay.<votre-sous-domaine>.workers.dev`.
(Après une modification de `room.js` ou `worker.js`, il suffit de relancer `npx wrangler deploy`.)
Vérifier dans le navigateur : la page doit afficher « Volcano Rush relay OK ».

Ensuite, mettre cette adresse **en `wss://`** dans le jeu, de l'une des deux façons suivantes :
- dans `build_optimized\Volcano_Data\StreamingAssets\online_server.txt`, sur la dernière ligne, par exemple
  `wss://volcano-rush-relay.<votre-nom>.workers.dev`. Il faut le faire avant de distribuer le jeu, pour que tous les joueurs aient la bonne adresse ;
- ou dans le champ **Server** de l'écran Online (le jeu s'en souvient).

Tester le serveur déployé : `node test-relay.js wss://volcano-rush-relay.<votre-nom>.workers.dev` doit afficher « All relay tests passed ».

### Jouer en réseau local, sans Internet
Sur un des PC : `cd Server`, `npm install`, puis `node server-node.js` (port 8787).
Sur chaque PC, dans le champ Server : `ws://<IP du PC serveur>:8787`, par exemple `ws://192.168.1.20:8787`.
Le pare-feu Windows doit autoriser Node.js sur le port 8787.

## 3. Comment c'est fait
- `Assets/Scripts/VolcanoNet/` :
  - `NetSocket` : client WebSocket ;
  - `NetSession` : connexion, salle, reconnexion, lancement de la partie ;
  - `NetGame` : synchronisation ;
  - `OnlineLobbyUI` : menus ;
  - `NetHud` : affichage en jeu et blocage des clics hors de son tour ;
  - `NetAutoStart` : automatisation des tests.
- **Synchronisation déterministe** : chaque PC fait tourner toute la partie. Le jeu n'attend une action qu'à des « points d'entrée » numérotés : début de tour, dés, Jester, carrefour, question, réponses, side quest, grotte, fin de tour. Seul le PC du joueur actif peut répondre. Son action passe par le serveur, qui la renvoie à tout le monde, lui compris, et chaque PC l'applique au même point. Les décisions aléatoires passent par un générateur partagé, ré-initialisé à chaque tour avec la même graine sur tous les PC : résultat des dés, capacités Werewolf et Knight, cases bonus et pièges. La carte (cases puzzle, bonus, pièges, domaines des quiz) et les positions de départ viennent de la graine de la salle. Les questions sont choisies par le joueur actif et envoyées en entier.
- **Contrôle** : à la fin de chaque tour, le joueur actif envoie l'état de la partie (cœurs, Elo, case, recharge, victoire). Les autres comparent et corrigent si besoin ; le log affiche alors « DESYNC ».
- **Fichiers du jeu modifiés** (ajouts protégés par `if (NetGame.Online)`, le mode local ne passe jamais par là) : `Game_logic`, `GameManager`, `Player`, `Dice`, `Junction_handler`, `Select_button`, `NormalQuizManager`, `AnswerData`, `Question`, `CaveScript`, `BuffTiles`, `DebuffTiles`, `PuzzleMiniGame`, `MazeMiniGame`, `PotionMiniGame`.

- **Chat** (`NetChat.cs`, message `chat` de `room.js`) : il ne passe pas par les actions numérotées du jeu, donc il ne peut pas créer de désynchro. Le relais nettoie le texte et limite le débit.
- **Version du contenu** : `NetSession.ContentVersion` (2 depuis la v4.2) est envoyée à la connexion. Le relais refuse un joueur qui n'a pas la même que la salle, car une banque de questions différente désynchroniserait la partie. Il faut l'augmenter de 1 à chaque changement des questions.

## 4. Tests automatiques
Voir l'en-tête de `NetAutoStart.cs`. Exemple avec 2 fenêtres jouées par des bots :
```
node Server\server-node.js
Volcano.exe -netserver ws://127.0.0.1:8787 -nethost TEST01 -netplayers 2 -netname Alice -netbot -netprofile a -logFile a.log
Volcano.exe -batchmode -nographics -netserver ws://127.0.0.1:8787 -netjoin TEST01 -netname Bob -netchar Witch -netbot -netprofile b -logFile b.log
```
Chat : ajouter `-netchat "salut"` (envoie un message dans la salle et deux en jeu, ouvre le panneau, écrit `NetChat:` dans le log).
Dans les logs : `NetGame: turn N end ok: …` doit être identique sur tous les PC, et `desyncs=0`.


## 5. Tests effectués (11/12/2026)
| Test | Résultat |
|---|---|
| Relais : 16 tests de protocole (salle, code, personnages, ordre des actions, reconnexion, rejeu, migration de l'hôte) | 16/16 sur Node.js, 16/16 sur `wrangler dev` (moteur Cloudflare), 16/16 sur le serveur Cloudflare déployé |
| 2 joueurs sur 2 instances (serveur local) | 10 tours identiques (cœurs, Elo, cases), 0 désynchro, 0 exception |
| Crash d'un joueur, puis `RESUME GAME` | Tour du joueur absent passé ; au retour, 63 actions rejouées en accéléré, même état, il rejoue son tour |
| Joueur coupé en plein tour | L'hôte reprend la main au bout de 3 s et finit le tour (carrefour, quiz, puzzle) |
| 4 joueurs dans la même salle (mode Rush) | 19 tours identiques sur les 4 PC, 0 désynchro, 0 exception |
| L'hôte quitte (4 joueurs) | Un autre joueur devient hôte et les tours de l'ancien hôte sont passés |
| **Via Internet (Cloudflare)**, 2 joueurs | Partie OK, ping de 90 à 450 ms ; crash puis reprise via Internet OK |
| Fin de partie par le timer (Rush, Nightmare) | Volcan et défaite sur les 2 PC au même tour, retour au menu |
| Quiz vu par un spectateur | Même question, réponse choisie et correction affichées en direct |
| Mode local (4 joueurs, bot, 6 side quests) | Inchangé, 0 exception |
| **v4.2** : relais, 22 tests de protocole (chat et version comprises) | 22/22 sur Node.js et sur le serveur Cloudflare déployé |
| **v4.2** : 4 joueurs avec chat, via Internet (4 instances sur un PC) | 8 tours identiques, 0 désynchro, 0 exception ([détails](TESTS.md)) |

Deux PC physiques différents (avant la v4.2) : testé à la main depuis, tout fonctionne. Le test « Internet » du tableau fait passer deux instances du même PC par le serveur Cloudflare, en WSS sur Internet. C'est le même chemin réseau que pour deux PC distants.
Victoire (arrivée au sommet) : elle utilise le même mécanisme que la défaite (état `win` vérifié à chaque fin de tour). Elle n'a pas été atteinte pendant les tests automatiques (une partie complète dure plus de 30 min), mais une partie complète gagnée en ligne a été jouée à la main depuis : tout fonctionne.

## 6. Limites
- Les mini-jeux (labyrinthe, potions, puzzle) se jouent sur le PC du joueur actif. Les autres voient le panneau du mini-jeu et le résultat (gagné ou perdu), mais pas chaque mouvement de souris.
- Il faut la même version du jeu sur tous les PC. Le serveur refuse une version de protocole différente.
- Le chat vocal n'est pas inclus.
- Sur le plan gratuit de Cloudflare, une salle disparaît quand tous les joueurs sont déconnectés depuis un moment : on ne peut pas reprendre une partie si tout le monde l'a quittée.
