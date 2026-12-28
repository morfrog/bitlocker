# BitLocker Manager

Eine kleine Windows-App, die Ihre BitLocker-Laufwerke anzeigt und mehrere auf einmal entsperrt oder sperrt.

## Was die App kann

- Sie zeigt für jedes Laufwerk an, wie groß es ist, welchen Status es hat, ob Windows es automatisch entsperrt und ob es ein Kennwort hat. Klicken Sie auf eine Spalte, um danach zu sortieren, oder verwenden Sie die Filterschaltfläche der Spalte.
- Sie entsperrt alle gesperrten Laufwerke, die Sie auswählen, mit einem Kennwort oder einem 48-stelligen Wiederherstellungsschlüssel. **Strg+L** wählt alle gesperrten Laufwerke aus.
- Sie sperrt Laufwerke. Dabei erzwingt sie das Sperren nie, solange noch Dateien geöffnet sind.
- Sie deaktiviert die automatische Entsperrung, sodass ein Laufwerk nach einem Neustart gesperrt bleibt, bis Sie es entsperren. Windows Home kann das nicht. Dort sperrt die App das Laufwerk stattdessen bei jedem Start von Windows.
- Sie legt ein Kennwort für ein Laufwerk fest, das noch keines hat. Unter Windows Home funktioniert das Kennwort nur in dieser App. Siehe [So erstellen Sie ein kennwortgeschütztes Laufwerk unter Windows Home](#kennwortgeschütztes-laufwerk-unter-windows-home-erstellen).
- Sie ist auf Englisch, Deutsch, Französisch, Spanisch, Italienisch, brasilianischem Portugiesisch, Japanisch und vereinfachtem Chinesisch verfügbar. Sie verwendet dieselbe Sprache wie Windows, sofern Sie in den **Einstellungen** keine andere auswählen.

> **Speichern Sie zuerst Ihre Wiederherstellungsschlüssel.** Ohne Kennwort oder Wiederherstellungsschlüssel lässt sich ein gesperrtes Laufwerk nicht mehr öffnen. Windows speichert Wiederherstellungsschlüssel häufig in Ihrem [Microsoft-Konto](https://account.microsoft.com/devices/recoverykey).

## Installation

Führen Sie `BitLockerManager.msi` aus. Sie werden gefragt, wie die App ausgeführt werden soll:

- **Dienst und App** (Service and app) (empfohlen): Ein Dienst im Hintergrund erledigt die Arbeit. Die App benötigt keine Administratorrechte.
- **Eigenständige App** (Standalone app): Es gibt keinen Dienst, und die App fragt bei jedem Öffnen nach Administratorrechten.

Wenn Sie später wechseln möchten, deinstallieren Sie die App und führen Sie das Installationsprogramm erneut aus. Unter Windows Home müssen Sie die Kennwörter Ihrer Laufwerke dann erneut festlegen. Bewahren Sie daher die Wiederherstellungsschlüssel der Laufwerke auf.

Auf der letzten Seite können Sie die App direkt öffnen lassen.

Wenn Sie die App deinstallieren, wird **Beim Start ausführen** deaktiviert, und Laufwerke werden beim Start von Windows nicht mehr gesperrt. Kennwörter, die nur in dieser App funktionieren, bleiben erhalten, falls Sie die App wieder installieren. Um auch diese zu löschen, entfernen Sie vor der Deinstallation jedes einzelne Kennwort, wie unter [Kennwörter unter Windows Home](#kennwörter-unter-windows-home) beschrieben, oder löschen Sie den dort genannten Ordner.

Sie können die App auch ausführen, ohne sie zu installieren. Sie bietet dann an, den Dienst zu installieren oder eigenständig zu laufen.

## Kennwortgeschütztes Laufwerk unter Windows Home erstellen

Windows Home bietet keine Möglichkeit, BitLocker für ein Laufwerk Ihrer Wahl zu aktivieren. Wenn aber die Geräteverschlüsselung aktiviert ist, kann Windows eine neue Partition auf Ihrem internen Laufwerk von selbst verschlüsseln. Diese App kann die Partition dann sperren und mit einem Kennwort öffnen.

**Die Einschränkung unter Windows Home:** Windows öffnet das Laufwerk bei jedem Start von selbst, und unter Home lässt sich das nicht deaktivieren. Die App kann es sofort wieder sperren, aber es ist zunächst einige Sekunden lang offen. Bei Windows Pro gibt es diese Einschränkung nicht.

**1. Prüfen Sie, ob die Geräteverschlüsselung aktiviert ist.** Öffnen Sie **Einstellungen > Datenschutz und Sicherheit > Geräteverschlüsselung**. Wenn sie dort nicht aufgeführt ist, sind Sie entweder nicht als Administrator angemeldet, oder dieser PC unterstützt sie nicht. Ohne sie funktionieren diese Schritte nicht. Wenn Sie sie aktivieren, wird auch Ihr Windows-Laufwerk verschlüsselt. Stellen Sie daher sicher, dass Sie auch den Wiederherstellungsschlüssel dieses Laufwerks finden können.

**2. Erstellen Sie die Partition.** Sichern Sie vorher alles Wichtige, denn hierbei wird Ihr Hauptlaufwerk verändert.

1. Klicken Sie mit der rechten Maustaste auf die Schaltfläche „Start“, und wählen Sie **Datenträgerverwaltung**.
2. Klicken Sie mit der rechten Maustaste auf Ihre Partition **C:**, wählen Sie **Volume verkleinern**, und geben Sie die gewünschte Größe des neuen Laufwerks in MB ein (10240 sind 10 GB).
3. Klicken Sie mit der rechten Maustaste auf den neuen Bereich **Nicht zugeordnet**, wählen Sie **Neues einfaches Volume**, und folgen Sie den Schritten. Verwenden Sie NTFS, und weisen Sie einen Laufwerkbuchstaben zu.

**3. Warten Sie, bis Windows sie verschlüsselt hat.** Öffnen Sie diese App, und klicken Sie auf **Aktualisieren**, bis das neue Laufwerk den Status **Entsperrt** hat. **Wird verschlüsselt** bedeutet, dass der Vorgang noch nicht abgeschlossen ist. Wenn es bei **Nicht verschlüsselt** bleibt, starten Sie Windows neu, und sehen Sie noch einmal nach. Speichern Sie nichts Privates darauf, bis es verschlüsselt ist.

**4. Speichern Sie den Wiederherstellungsschlüssel.** Jedes Laufwerk hat einen eigenen. Sie finden ihn in Ihrem [Microsoft-Konto](https://account.microsoft.com/devices/recoverykey). Bewahren Sie eine Kopie an einem anderen Ort als auf diesem PC auf. Unter **Kennwort festlegen** wird die Schlüssel-ID angezeigt, nach der Sie suchen müssen.

**5. Legen Sie ein Kennwort fest.** Wählen Sie das Laufwerk aus, klicken Sie auf den Pfeil neben **Sperren**, und wählen Sie **Kennwort festlegen**. Wenn Sie den Dienst installiert haben, geben Sie auch den Wiederherstellungsschlüssel des Laufwerks ein, um zu bestätigen, dass es Ihnen gehört. Testen Sie das Kennwort dann: Klicken Sie auf **Sperren**, und entsperren Sie das Laufwerk mit dem Kennwort.

**6. Deaktivieren Sie die automatische Entsperrung.** Wählen Sie das Laufwerk aus, wählen Sie im selben Menü **Automatische Entsperrung deaktivieren**, und folgen Sie den Schritten. Weil Windows Home das nicht zulässt, wird das Laufwerk stattdessen bei jedem Start von Windows gesperrt. Der Dienst erledigt das von selbst. Eine eigenständige App erledigt es, wenn Sie sich anmelden. Dazu aktiviert sie **Beim Start ausführen** und **Minimiert ausführen** in den **Einstellungen**. In der Spalte „Auto-Entsperren“ steht dann **Sperrt beim Start**. Um das rückgängig zu machen, wählen Sie **Nicht mehr beim Start sperren**.

**7. Starten Sie den PC neu, und prüfen Sie, ob das Laufwerk gesperrt ist.** Öffnen Sie dann diese App, um es zu entsperren. Wenn ein Programm das Laufwerk beim Start von Windows verwendet hat, bleibt es offen, und die App weist Sie beim Öffnen darauf hin.

Bei einer eigenständigen App bleibt das Laufwerk offen, bis Sie sich bei Windows anmelden. Wenn sich jemand anderes zuerst anmeldet, kann diese Person auf die Daten darauf zugreifen. Der Dienst sperrt es unabhängig davon, wer sich anmeldet. Wenn Sie eine eigenständige App ausführen, ohne sie zu installieren, fragt Windows bei jedem Start der App nach Administratorrechten.

Windows bewahrt weiterhin einen eigenen Schlüssel für das Laufwerk auf Ihrem Windows-Laufwerk auf. Das Sperren beim Start hält andere im Alltag fern, ist aber nicht so sicher, wie die automatische Entsperrung wirklich zu deaktivieren.

Sobald das Laufwerk entsperrt ist, ist es für alle, die den PC verwenden, und für jedes Programm offen, bis Sie es sperren. Installieren Sie keine Programme darauf, und bewahren Sie dort keine Dateien auf, die Windows beim Start benötigt.

Das Kennwort funktioniert nur in dieser App. Unter [Kennwörter unter Windows Home](#kennwörter-unter-windows-home) erfahren Sie, was das bedeutet und wie es geschützt ist.

## Wie mit Kennwörtern umgegangen wird

Das letzte Kennwort, das funktioniert hat, wird verschlüsselt im Arbeitsspeicher aufbewahrt, bis die App geschlossen wird, damit es das nächste Laufwerk entsperren kann. Es wird nie auf einem Datenträger gespeichert.

Solange Sie das Kennwortfeld nicht bearbeiten, enthält es ein falsches Kennwort gleicher Länge, damit Software, die das Feld ausliest, das echte nicht sehen kann. Das echte Kennwort kehrt zurück, wenn Sie in das Feld wechseln, es bearbeiten oder auf die Augenschaltfläche klicken. Nach fünf Sekunden ohne Eingabe wird es wieder ausgetauscht.

Das schützt nicht vor Software, die als Administrator ausgeführt wird, und auch nicht, während Sie tippen. Jeder, der an der Tastatur sitzt, kann auf die Augenschaltfläche klicken.

### Kennwörter unter Windows Home

Windows Home kann Laufwerken keine Kennwörter hinzufügen. Stattdessen liest die App den Wiederherstellungsschlüssel des Laufwerks aus Windows aus, verschlüsselt ihn mit Ihrem Kennwort und dem Sicherheitschip (TPM) dieses PCs und speichert ihn auf diesem PC. Wenn Sie das Kennwort eingeben, entschlüsselt die App den Wiederherstellungsschlüssel und entsperrt damit das Laufwerk.

- Es funktioniert nur in dieser App und auf diesem PC. Bei einer eigenständigen App funktioniert es außerdem nur mit demselben Windows-Konto. Der Explorer und andere PCs fragen weiterhin nach dem Wiederherstellungsschlüssel.
- **Bewahren Sie den Wiederherstellungsschlüssel auch an einem anderen Ort auf.** Wenn Sie das Kennwort vergessen, Windows neu installieren oder das TPM zurückgesetzt wird, ist er die einzige Möglichkeit, das Laufwerk zu öffnen.
- Die Dateien befinden sich in `C:\ProgramData\BitLocker drives`. Diesen Ordner können nur Administratoren öffnen. Die Dateien sind nach der ID des Wiederherstellungsschlüssels benannt.
- Um ein Kennwort zu entfernen, wählen Sie **Kennwort festlegen**, und geben Sie den Wiederherstellungsschlüssel des Laufwerks als neues Kennwort ein. Die App bietet dann an, das von ihr gespeicherte Kennwort zu löschen.
- Eine Kopie einer Datei ist auf einem anderen PC nutzlos, selbst mit dem richtigen Kennwort.
- Software, die auf diesem PC als Administrator ausgeführt wird, könnte trotzdem versuchen, das Kennwort zu erraten. Verwenden Sie daher ein langes. Jeder Versuch benötigt 512 MB Arbeitsspeicher und dauert etwa eine Sekunde.
- Wenn Sie das Kennwort ändern, wirkt sich das nicht auf alte Kopien der Datei aus. Auf diesem PC lassen sie sich weiterhin mit dem alten Kennwort öffnen, bis der Wiederherstellungsschlüssel des Laufwerks ersetzt wird.

Der Schlüssel wird mit AES-256 verschlüsselt und mit HMAC-SHA256 authentifiziert. Beide Schlüssel benötigen das Kennwort, das mit scrypt (N = 2^19, r = 8, p = 1) und einem zufälligen Salt gestreckt wird, sowie ein zufälliges Geheimnis, das mit einem RSA-Schlüssel verschlüsselt ist, der das TPM nie verlässt. Wenn das TPM nicht verwendet werden kann, wird nichts gespeichert.

## Wie der Dienst geschützt ist

Die App kommuniziert mit dem Dienst über eine Named Pipe, die nur auf diesem PC funktioniert.

- Bevor die App etwas sendet, prüft sie bei Windows, ob die Pipe zum installierten Dienst gehört.
- Der Dienst prüft, welches Programm ihn aufruft. Es muss die App im Installationsordner sein, den nur Administratoren ändern können. Wenn der Dienst signiert ist, muss die App dieselbe Signatur haben.
- Die App muss außerdem eine zufällige Abfrage beantworten. Dazu verwendet sie ein Geheimnis, das der Dienst bei jedem Start neu erzeugt.
- Jeder, der an diesem PC angemeldet ist, kann mit der App Laufwerke anzeigen, sie sperren, sie mit dem richtigen Kennwort oder Schlüssel entsperren und die automatische Entsperrung deaktivieren.
- Um ein Kennwort festzulegen oder um ein Laufwerk nicht mehr beim Start sperren zu lassen, ist der Wiederherstellungsschlüssel oder das aktuelle Kennwort des Laufwerks erforderlich. Der Dienst prüft das selbst. Nach einer falschen Eingabe wartet er eine Sekunde, bevor er die nächste prüft.
- Signierte Versionen laden keine Bibliotheken, die nicht dieselbe Signatur haben.

Das hält Software, die als Administrator ausgeführt wird, nicht auf. Software, die unter Ihrem Benutzerkonto ausgeführt wird, könnte die App trotzdem manipulieren, während sie geöffnet ist, oder sehen, was Sie eingeben.
