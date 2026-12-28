# BitLocker Manager

Une petite application Windows qui affiche vos lecteurs BitLocker et permet d'en déverrouiller ou d'en verrouiller plusieurs à la fois.

## Ce que fait l'application

- Affiche la taille et l'état de chaque lecteur, et indique si Windows le déverrouille automatiquement et s'il a un mot de passe. Cliquez sur une colonne pour trier les lecteurs, ou utilisez son bouton de filtre.
- Déverrouille tous les lecteurs verrouillés que vous sélectionnez, avec un mot de passe ou une clé de récupération à 48 chiffres. **Ctrl+L** sélectionne tous les lecteurs verrouillés.
- Verrouille les lecteurs. Elle ne force jamais la fermeture d'un lecteur tant que des fichiers sont ouverts.
- Désactive le déverrouillage automatique : après un redémarrage, le lecteur reste ainsi verrouillé jusqu'à ce que vous le déverrouilliez. Windows Famille ne le permet pas : dans ce cas, l'application verrouille plutôt le lecteur à chaque démarrage de Windows.
- Définit un mot de passe pour un lecteur qui n'en a pas. Avec Windows Famille, le mot de passe fonctionne uniquement dans cette application. Voir [comment créer un lecteur protégé par mot de passe avec Windows Famille](#créer-un-lecteur-protégé-par-mot-de-passe-avec-windows-famille).
- Fonctionne en anglais, allemand, français, espagnol, italien, portugais du Brésil, japonais et chinois simplifié. Elle utilise la même langue que Windows, sauf si vous en choisissez une autre dans **Paramètres**.

> **Enregistrez d'abord vos clés de récupération.** Sans mot de passe ni clé de récupération, un lecteur verrouillé ne peut plus être ouvert. Windows enregistre souvent les clés de récupération dans votre [compte Microsoft](https://account.microsoft.com/devices/recoverykey).

## Installer l'application

Lancez `BitLockerManager.msi`. Le programme d'installation demande comment l'application doit fonctionner :

- **Service et application** (Service and app) (recommandé) : un service en arrière-plan fait le travail. L'application n'a pas besoin des droits d'administrateur.
- **Application autonome** (Standalone app) : il n'y a pas de service, et l'application demande les droits d'administrateur chaque fois que vous l'ouvrez.

Pour changer de mode plus tard, désinstallez l'application et relancez le programme d'installation. Avec Windows Famille, vous devrez ensuite définir à nouveau les mots de passe de vos lecteurs : conservez donc leurs clés de récupération.

La dernière page peut ouvrir l'application pour vous.

La désinstallation de l'application désactive **Lancer au démarrage**, et les lecteurs ne sont plus verrouillés au démarrage de Windows. Les mots de passe qui fonctionnent uniquement dans cette application sont conservés, au cas où vous la réinstalleriez. Pour les supprimer aussi, supprimez d'abord chacun d'eux comme indiqué dans [Mots de passe avec Windows Famille](#mots-de-passe-avec-windows-famille), ou supprimez le dossier mentionné dans cette section.

Vous pouvez aussi lancer l'application sans l'installer. Elle propose alors d'installer le service ou de fonctionner de manière autonome.

## Créer un lecteur protégé par mot de passe avec Windows Famille

Windows Famille ne propose aucune option pour activer BitLocker sur un lecteur de votre choix. Toutefois, si sa fonctionnalité Chiffrement de l'appareil est activée, Windows peut chiffrer de lui-même une nouvelle partition de votre disque interne. Cette application peut ensuite verrouiller cette partition et l'ouvrir avec un mot de passe.

**La limite de Windows Famille :** Windows ouvre le lecteur de lui-même à chaque démarrage, et l'édition Famille ne peut pas désactiver ce comportement. L'application peut le reverrouiller aussitôt, mais il est d'abord ouvert pendant quelques secondes. Windows Professionnel n'a pas cette limite.

**1. Vérifiez que le chiffrement de l'appareil est activé.** Ouvrez **Paramètres > Confidentialité et sécurité > Chiffrement de l'appareil**. Si cette option n'apparaît pas, soit vous n'avez pas ouvert de session en tant qu'administrateur, soit ce PC ne la prend pas en charge. Sans elle, ces étapes ne fonctionneront pas. L'activer chiffre aussi votre lecteur Windows : assurez-vous donc de pouvoir retrouver également la clé de récupération de ce lecteur.

**2. Créez la partition.** Sauvegardez d'abord tout ce qui est important, car cette opération modifie votre disque principal.

1. Faites un clic droit sur le bouton Démarrer et choisissez **Gestion des disques**.
2. Faites un clic droit sur votre partition **C:**, choisissez **Réduire le volume**, puis saisissez la taille souhaitée pour le nouveau lecteur, en Mo (10240 correspond à 10 Go).
3. Faites un clic droit sur le nouvel espace **Non alloué**, choisissez **Nouveau volume simple**, puis suivez les étapes. Utilisez NTFS et attribuez une lettre au lecteur.

**3. Attendez que Windows la chiffre.** Ouvrez cette application et appuyez sur **Actualiser** jusqu'à ce que l'état du nouveau lecteur soit **Déverrouillé**. **Chiffrement en cours** signifie que ce n'est pas terminé. Si l'état reste **Non chiffré**, redémarrez Windows et vérifiez à nouveau. N'y mettez rien de confidentiel tant que le lecteur n'est pas chiffré.

**4. Enregistrez sa clé de récupération.** Chaque lecteur a la sienne. Retrouvez-la dans votre [compte Microsoft](https://account.microsoft.com/devices/recoverykey), et conservez-en une copie ailleurs que sur ce PC. **Définir un mot de passe** affiche l'ID de clé à rechercher.

**5. Définissez un mot de passe.** Sélectionnez le lecteur, appuyez sur la flèche à côté de **Verrouiller**, puis choisissez **Définir un mot de passe**. Si vous avez installé le service, saisissez aussi la clé de récupération du lecteur, pour prouver qu'il est à vous. Faites ensuite un test : appuyez sur **Verrouiller**, puis déverrouillez le lecteur avec le mot de passe.

**6. Désactivez le déverrouillage automatique.** Sélectionnez le lecteur, choisissez **Désactiver le déverrouillage automatique** dans le même menu, puis suivez les étapes. Comme Windows Famille refuse cette opération, le lecteur est plutôt verrouillé à chaque démarrage de Windows. Le service s'en charge de lui-même. Une application autonome le fait quand vous ouvrez une session : elle active donc **Lancer au démarrage** et **Lancer en mode réduit** dans **Paramètres**. La colonne Déverr. auto affiche alors **Verr. au démarrage**. Pour revenir en arrière, choisissez **Ne plus verrouiller au démarrage**.

**7. Redémarrez, et vérifiez que le lecteur est verrouillé.** Ouvrez ensuite cette application pour le déverrouiller. Si un programme utilisait le lecteur au démarrage de Windows, le lecteur reste ouvert, et l'application vous le signale quand vous l'ouvrez.

Avec une application autonome, le lecteur reste ouvert jusqu'à ce que vous ouvriez une session Windows, et si une autre personne ouvre une session avant vous, elle peut accéder à son contenu. Le service, lui, le verrouille quelle que soit la personne qui ouvre une session. Si vous utilisez une application autonome sans l'installer, Windows demande les droits d'administrateur à chaque fois qu'elle se lance.

Windows conserve toujours sa propre clé du lecteur sur votre lecteur Windows. Le verrouillage au démarrage empêche les autres d'y accéder dans l'usage quotidien, mais il n'est pas aussi sûr qu'une véritable désactivation du déverrouillage automatique.

Une fois déverrouillé, le lecteur est accessible à toute personne utilisant le PC, et à tout programme, jusqu'à ce que vous le verrouilliez. N'y installez pas de programmes, et n'y conservez pas de fichiers dont Windows a besoin au démarrage.

Le mot de passe fonctionne uniquement dans cette application. Consultez [Mots de passe avec Windows Famille](#mots-de-passe-avec-windows-famille) pour savoir ce que cela implique et comment il est protégé.

## Comment les mots de passe sont gérés

Le dernier mot de passe qui a fonctionné est conservé en mémoire, chiffré, jusqu'à la fermeture de l'application, afin de pouvoir déverrouiller le lecteur suivant. Il n'est jamais enregistré sur le disque.

Tant que vous ne la modifiez pas, la zone de mot de passe contient un faux mot de passe de même longueur, afin qu'un logiciel qui lit cette zone ne puisse pas voir le vrai. Le vrai mot de passe revient quand vous placez le curseur dans la zone, que vous la modifiez ou que vous appuyez sur le bouton en forme d'œil, puis il est de nouveau remplacé après cinq secondes sans saisie.

Cela ne protège pas contre les logiciels exécutés en tant qu'administrateur, ni pendant que vous tapez. Toute personne au clavier peut appuyer sur le bouton en forme d'œil.

### Mots de passe avec Windows Famille

Windows Famille ne peut pas ajouter de mot de passe aux lecteurs. À la place, l'application lit la clé de récupération du lecteur auprès de Windows, la chiffre avec votre mot de passe et la puce de sécurité (TPM) de ce PC, puis l'enregistre sur ce PC. Quand vous saisissez le mot de passe, l'application déchiffre la clé de récupération et s'en sert pour déverrouiller le lecteur.

- Il fonctionne uniquement dans cette application, sur ce PC. Avec une application autonome, il ne fonctionne en outre qu'à partir du même compte Windows. L'Explorateur de fichiers et les autres PC demandent toujours la clé de récupération.
- **Conservez aussi la clé de récupération ailleurs.** Si vous oubliez le mot de passe, si vous réinstallez Windows ou si le TPM est réinitialisé, c'est le seul moyen d'accéder au lecteur.
- Les fichiers se trouvent dans `C:\ProgramData\BitLocker drives`, que seuls les administrateurs peuvent ouvrir. Le nom de chaque fichier est l'ID de la clé de récupération.
- Pour supprimer un mot de passe, choisissez **Définir un mot de passe** et saisissez la clé de récupération du lecteur comme nouveau mot de passe. L'application propose alors de supprimer celui qu'elle a enregistré.
- La copie d'un fichier est inutilisable sur un autre PC, même avec le bon mot de passe.
- Un logiciel exécuté en tant qu'administrateur sur ce PC pourrait tout de même essayer de deviner le mot de passe : choisissez-en donc un long. Chaque essai nécessite 512 Mo de mémoire et prend environ une seconde.
- Changer le mot de passe n'a pas d'effet sur les anciennes copies du fichier. Sur ce PC, elles s'ouvrent toujours avec l'ancien mot de passe tant que la clé de récupération du lecteur n'a pas été remplacée.

La clé est chiffrée avec AES-256 et authentifiée avec HMAC-SHA256. Les deux clés nécessitent le mot de passe, renforcé avec scrypt (N = 2^19, r = 8, p = 1) et un sel aléatoire, ainsi qu'un secret aléatoire chiffré par une clé RSA qui ne quitte jamais le TPM. Si le TPM ne peut pas être utilisé, rien n'est enregistré.

## Comment le service est protégé

L'application communique avec le service par un canal nommé, qui fonctionne uniquement sur ce PC.

- Avant d'envoyer quoi que ce soit, l'application vérifie auprès de Windows que le canal appartient bien au service installé.
- Le service vérifie quel programme l'appelle. Il doit s'agir de l'application du dossier d'installation, que seuls les administrateurs peuvent modifier. Si le service est signé, l'application doit avoir la même signature.
- L'application doit aussi répondre à un défi aléatoire, à l'aide d'un secret que le service crée à chaque démarrage.
- Toute personne ayant ouvert une session sur ce PC peut utiliser l'application pour afficher les lecteurs, les verrouiller, les déverrouiller avec le bon mot de passe ou la bonne clé, et désactiver le déverrouillage automatique.
- Pour définir un mot de passe, ou pour ne plus verrouiller un lecteur au démarrage, il faut la clé de récupération du lecteur ou son mot de passe actuel. Le service le vérifie lui-même. Après une erreur, il attend une seconde avant d'en essayer un autre.
- Les versions signées refusent de charger les bibliothèques qui n'ont pas la même signature.

Cela n'arrête pas les logiciels exécutés en tant qu'administrateur. Un logiciel exécuté sous votre compte pourrait tout de même altérer l'application pendant qu'elle est ouverte, ou voir ce que vous tapez.
