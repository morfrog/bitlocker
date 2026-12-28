# BitLocker Manager

Una piccola app per Windows che elenca le tue unità BitLocker e ne sblocca o blocca più di una alla volta.

## Cosa fa

- Elenca dimensioni e stato di ogni unità, e indica se Windows la sblocca automaticamente e se ha una password. Fai clic su una colonna per ordinare l'elenco in base a essa, oppure usa il relativo pulsante di filtro.
- Sblocca tutte le unità bloccate che selezioni, con una password o una chiave di ripristino di 48 cifre. **CTRL+L** seleziona tutte le unità bloccate.
- Blocca le unità. Non forza mai la chiusura di un'unità mentre ci sono file aperti.
- Disattiva lo sblocco automatico, così dopo un riavvio un'unità resta bloccata finché non la sblocchi. Windows Home non può farlo, quindi in quel caso l'app blocca invece l'unità a ogni avvio di Windows.
- Imposta una password su un'unità che non ne ha. In Windows Home la password funziona solo in questa app. Vedi [come creare un'unità protetta da password in Windows Home](#creare-ununità-protetta-da-password-in-windows-home).
- Funziona in inglese, tedesco, francese, spagnolo, italiano, portoghese brasiliano, giapponese e cinese semplificato. Usa la stessa lingua di Windows, a meno che tu non ne scelga un'altra in **Impostazioni**.

> **Salva prima le chiavi di ripristino.** Senza una password o una chiave di ripristino, un'unità bloccata non può più essere aperta. Spesso Windows salva le chiavi di ripristino nel tuo [account Microsoft](https://account.microsoft.com/devices/recoverykey).

## Installazione

Esegui `BitLockerManager.msi`. Ti chiederà come eseguire l'app:

- **Servizio e app** (Service and app) (consigliato): un servizio in background svolge il lavoro. L'app non ha bisogno dei diritti di amministratore.
- **App autonoma** (Standalone app): non c'è alcun servizio e l'app chiede i diritti di amministratore ogni volta che la apri.

Per cambiare modalità in seguito, disinstalla l'app ed esegui di nuovo il programma di installazione. In Windows Home dovrai poi impostare di nuovo le password delle unità, quindi conserva le relative chiavi di ripristino.

L'ultima pagina può aprire l'app per te.

La disinstallazione dell'app disattiva **Esegui all'avvio** e le unità non vengono più bloccate all'avvio di Windows. Le password che funzionano solo in questa app vengono conservate, nel caso la installassi di nuovo. Per eliminare anche quelle, rimuovile prima una per una, come descritto in [Password in Windows Home](#password-in-windows-home), oppure elimina la cartella indicata in quella sezione.

Puoi anche eseguire l'app senza installarla. Ti proporrà di installare il servizio o di eseguirla in modo autonomo.

## Creare un'unità protetta da password in Windows Home

Windows Home non ha un'opzione per attivare BitLocker su un'unità a tua scelta. Se però la funzionalità Crittografia dispositivo è attiva, Windows può crittografare da solo una nuova partizione sull'unità interna. Questa app può poi bloccare quella partizione e aprirla con una password.

**Il limite di Windows Home:** Windows apre da solo l'unità a ogni avvio e l'edizione Home non può disattivare questo comportamento. L'app può bloccarla di nuovo subito, ma prima l'unità resta aperta per alcuni secondi. Windows Pro non ha questo limite.

**1. Verifica che Crittografia dispositivo sia attiva.** Apri **Impostazioni > Privacy e sicurezza > Crittografia dispositivo**. Se non è nell'elenco, non hai eseguito l'accesso come amministratore oppure questo PC non la supporta. Senza di essa, questi passaggi non funzioneranno. Se la attivi, viene crittografata anche l'unità di Windows, quindi assicurati di poter trovare anche la chiave di ripristino di quell'unità.

**2. Crea la partizione.** Esegui prima il backup di tutto ciò che è importante, perché questa operazione modifica l'unità principale.

1. Fai clic con il pulsante destro del mouse sul pulsante Start e scegli **Gestione disco**.
2. Fai clic con il pulsante destro del mouse sulla partizione **C:**, scegli **Riduci volume** e immetti la dimensione che vuoi dare alla nuova unità, in MB (10240 corrisponde a 10 GB).
3. Fai clic con il pulsante destro del mouse sul nuovo spazio **Non allocata**, scegli **Nuovo volume semplice** e segui i passaggi. Usa NTFS e assegna una lettera di unità.

**3. Attendi che Windows la crittografi.** Apri questa app e premi **Aggiorna** finché lo stato della nuova unità non è **Sbloccata**. **Crittografia in corso** significa che l'operazione non è terminata. Se lo stato resta **Non crittografata**, riavvia Windows e controlla di nuovo. Non mettere nulla di privato nell'unità finché non è crittografata.

**4. Salva la chiave di ripristino.** Ogni unità ha la propria. Trovala nel tuo [account Microsoft](https://account.microsoft.com/devices/recoverykey) e conservane una copia in un posto diverso da questo PC. **Imposta password** mostra l'ID chiave da cercare.

**5. Imposta una password.** Seleziona l'unità, premi la freccia accanto a **Blocca** e scegli **Imposta password**. Se hai installato il servizio, immetti anche la chiave di ripristino dell'unità, per dimostrare che è tua. Poi fai una prova: premi **Blocca** e sblocca l'unità con la password.

**6. Disattiva lo sblocco automatico.** Seleziona l'unità, scegli **Disattiva sblocco automatico** dallo stesso menu e segui i passaggi. Poiché Windows Home non lo consente, l'unità viene invece bloccata a ogni avvio di Windows. Il servizio lo fa da solo. Un'app autonoma lo fa quando accedi, quindi attiva **Esegui all'avvio** ed **Esegui ridotta a icona** in **Impostazioni**. La colonna Sblocco autom. mostra quindi **Blocco all'avvio**. Per annullare, scegli **Non bloccare più all'avvio**.

**7. Riavvia e verifica che l'unità sia bloccata.** Poi apri questa app per sbloccarla. Se un programma stava usando l'unità durante l'avvio di Windows, l'unità resta aperta e l'app te lo segnala quando la apri.

Con un'app autonoma, l'unità resta aperta finché non accedi a Windows e, se qualcun altro accede per primo, può aprirne il contenuto. Il servizio la blocca chiunque acceda. Se esegui un'app autonoma senza installarla, Windows chiede i diritti di amministratore a ogni avvio dell'app.

Windows conserva comunque una propria chiave per l'unità nell'unità di Windows. Il blocco all'avvio tiene fuori gli altri nell'uso quotidiano, ma non è sicuro quanto disattivare davvero lo sblocco automatico.

Una volta sbloccata, l'unità è aperta a chiunque usi il PC e a qualsiasi programma, finché non la blocchi. Non installarvi programmi e non conservarvi file di cui Windows ha bisogno all'avvio.

La password funziona solo in questa app. Vedi [Password in Windows Home](#password-in-windows-home) per sapere cosa comporta e come viene protetta.

## Come vengono gestite le password

L'ultima password che ha funzionato viene tenuta in memoria, crittografata, fino alla chiusura dell'app, in modo da poter sbloccare l'unità successiva. Non viene mai salvata su disco.

Quando non la stai modificando, la casella della password contiene una password fittizia della stessa lunghezza, così i software che leggono la casella non possono vedere quella vera. La password vera ritorna quando selezioni o modifichi la casella, oppure premi il pulsante con l'occhio, e viene sostituita di nuovo dopo cinque secondi senza digitare.

Questo non protegge dai software eseguiti come amministratore, né mentre stai digitando. Chiunque sia alla tastiera può premere il pulsante con l'occhio.

### Password in Windows Home

Windows Home non può aggiungere password alle unità. In alternativa, l'app legge da Windows la chiave di ripristino dell'unità, la crittografa con la tua password e con il chip di sicurezza (TPM) di questo PC, e la salva su questo PC. Quando digiti la password, l'app decrittografa la chiave di ripristino e la usa per sbloccare l'unità.

- Funziona solo in questa app, su questo PC. Con un'app autonoma, funziona inoltre solo dallo stesso account di Windows. Esplora file e gli altri PC continuano a chiedere la chiave di ripristino.
- **Conserva la chiave di ripristino anche altrove.** Se dimentichi la password, reinstalli Windows o il TPM viene reimpostato, è l'unico modo per accedere.
- I file si trovano in `C:\ProgramData\BitLocker drives`, che solo gli amministratori possono aprire. Il nome di ogni file è l'ID della chiave di ripristino.
- Per rimuovere una password, scegli **Imposta password** e immetti la chiave di ripristino dell'unità come nuova password. L'app ti proporrà quindi di eliminare quella che ha salvato.
- Una copia di un file è inutile su un altro PC, anche con la password corretta.
- Un software eseguito come amministratore su questo PC potrebbe comunque provare a indovinare la password, quindi usane una lunga. Ogni tentativo richiede 512 MB di memoria e circa un secondo.
- La modifica della password non ha effetto sulle vecchie copie del file. Su questo PC, quelle copie si aprono ancora con la vecchia password finché la chiave di ripristino dell'unità non viene sostituita.

La chiave è crittografata con AES-256 e autenticata con HMAC-SHA256. Entrambe le chiavi richiedono la password, elaborata con scrypt (N = 2^19, r = 8, p = 1) e un salt casuale, e un segreto casuale crittografato da una chiave RSA che non lascia mai il TPM. Se non è possibile usare il TPM, non viene salvato nulla.

## Come viene protetto il servizio

L'app comunica con il servizio tramite una named pipe, che funziona solo su questo PC.

- Prima di inviare qualsiasi cosa, l'app verifica con Windows che la pipe appartenga al servizio installato.
- Il servizio controlla quale programma lo sta chiamando. Deve essere l'app nella cartella di installazione, che solo gli amministratori possono modificare. Se il servizio è firmato, l'app deve avere la stessa firma.
- L'app deve anche rispondere a una richiesta di verifica casuale, usando un segreto che il servizio crea a ogni avvio.
- Chiunque abbia eseguito l'accesso a questo PC può usare l'app per elencare le unità, bloccarle, sbloccarle con la password o la chiave corretta e disattivare lo sblocco automatico.
- Per impostare una password, o per fare in modo che un'unità non venga più bloccata all'avvio, serve la chiave di ripristino dell'unità o la sua password attuale. È il servizio stesso a verificarla. Dopo un tentativo errato, attende un secondo prima di provarne un'altra.
- Le versioni firmate rifiutano di caricare librerie che non hanno la stessa firma.

Questo non ferma i software eseguiti come amministratore. Un software eseguito con il tuo account potrebbe comunque manomettere l'app mentre è aperta o vedere ciò che digiti.
