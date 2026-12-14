using System.Collections.Generic;

namespace WViewer.Localization
{
    // German texts. The key is the English text of the program (see Loc); a text with values uses the same {0}, {1} ...
    internal static class LocDe
    {
        internal static readonly Dictionary<string, string> Texts = new Dictionary<string, string>
        {
            // ---- Windows and dialog titles
            ["Error"] = "Fehler",
            ["Warning"] = "Warnung",
            ["Information"] = "Information",
            ["Confirm"] = "Bestätigen",
            ["Settings"] = "Einstellungen",
            ["Browser add-ons"] = "Browser-Add-ons",
            ["Invalid URL"] = "Ungültige URL",
            ["WebView2 Runtime missing"] = "WebView2-Runtime fehlt",

            // ---- Toolbar and sidebar
            ["Back"] = "Zurück",
            ["Forward"] = "Vorwärts",
            ["Reload (F5)"] = "Neu laden (F5)",
            ["Fullscreen"] = "Vollbild",
            ["Fullscreen (F11)"] = "Vollbild (F11)",
            ["Website address"] = "Website-Adresse",
            ["Multiview layout"] = "Multiview-Layout",
            ["Delete preset"] = "Preset löschen",
            ["Always on top"] = "Immer im Vordergrund",
            ["Keep this window above other windows"] = "Dieses Fenster über anderen Fenstern halten",
            ["Window stays above other windows"] = "Fenster bleibt über anderen Fenstern",
            ["Window can be covered by other windows"] = "Fenster kann von anderen Fenstern verdeckt werden",
            ["Appearance"] = "Darstellung",
            ["Theme"] = "Design",
            ["Language"] = "Sprache",

            // ---- Presets
            ["Preset name"] = "Name des Presets",
            ["New preset"] = "Neues Preset",
            ["Preset saved: {0}"] = "Preset gespeichert: {0}",
            ["Preset deleted: {0}"] = "Preset gelöscht: {0}",
            ["Preset loaded: {0}"] = "Preset geladen: {0}",
            ["Preset created: {0}"] = "Preset erstellt: {0}",
            ["Load preset"] = "Preset laden",
            ["No preset"] = "Kein Preset",
            ["No preset selected"] = "Kein Preset gewählt",
            ["Delete preset \"{0}\"?"] = "Preset „{0}“ löschen?",
            ["A preset with this name already exists."] = "Ein Preset mit diesem Namen existiert bereits.",
            ["The preset could not be saved."] = "Das Preset konnte nicht gespeichert werden.",
            ["The preset could not be renamed."] = "Das Preset konnte nicht umbenannt werden.",
            ["The preset could not be deleted."] = "Das Preset konnte nicht gelöscht werden.",
            ["No preset is selected."] = "Es ist kein Preset gewählt.",
            ["Preset name cannot be empty."] = "Der Name des Presets darf nicht leer sein.",
            ["The selected preset no longer exists."] = "Das gewählte Preset existiert nicht mehr.",

            ["View {0}"] = "Ansicht {0}",
            ["Insert quick link"] = "Schnellzugriff einfügen",
            ["Load"] = "Laden",
            ["A preset keeps a layout together with its websites. Create one with \"New preset\"."] = "Ein Preset merkt sich ein Layout mit seinen Websites. Lege mit „Neues Preset“ eines an.",

            ["Save as preset"] = "Als Preset speichern",
            ["Paste a link into the address bar or choose a site."] = "Link in die Adresszeile einfügen oder eine Seite wählen.",
            ["Or show several websites side by side:"] = "Oder mehrere Websites nebeneinander zeigen:",

            ["Window"] = "Fenster",
            ["Views"] = "Ansichten",

            ["Swap with another view: click or drag"] = "Mit anderer Ansicht tauschen: klicken oder ziehen",
            ["Click to swap"] = "Zum Tauschen klicken",
            ["Click to cancel"] = "Zum Abbrechen klicken",
            ["Undo close: {0}"] = "Schließen rückgängig: {0}",
            ["Current views"] = "Aktuelle Ansichten",
            ["Save changes to \"{0}\""] = "Änderungen in „{0}“ speichern",
            ["Name of the new preset"] = "Name des neuen Presets",
            ["Choose a preset..."] = "Preset wählen...",
            ["Choose a quick link..."] = "Schnellzugriff wählen...",
            ["Manage presets..."] = "Presets verwalten...",
            ["Manage quick links..."] = "Schnellzugriffe verwalten...",
            ["Edit"] = "Bearbeiten",
            ["Save as new preset"] = "Als neues Preset speichern",
            ["The changes of preset \"{0}\" are not saved."] = "Die Änderungen am Preset „{0}“ sind nicht gespeichert.",
            ["Save and close"] = "Speichern und beenden",
            ["Save and switch"] = "Speichern und wechseln",
            ["Switch without saving"] = "Nicht speichern und wechseln",
            ["Close without saving"] = "Nicht speichern und beenden",

            ["Manage quick links"] = "Schnellzugriffe verwalten",

            ["Website {0}"] = "Website {0}",

            ["Empty view"] = "Leere Ansicht",

            ["Open the front page"] = "Hauptseite öffnen",

            ["Preset is already open: {0}"] = "Preset ist bereits geöffnet: {0}",

            ["Player fullscreen"] = "Player im Vollbild",
            ["Players of streams and videos fill their view (Esc leads back to the page)"] = "Player von Streams und Videos füllen ihre Ansicht (Esc führt zurück zur Seite)",
            ["Pages are shown as they are"] = "Seiten werden normal angezeigt",

            ["Block ads"] = "Werbung blockieren",
            ["Ads and their popups are blocked (uBlock Origin Lite)"] = "Werbung und ihre Popups werden blockiert (uBlock Origin Lite)",
            ["Ads are not blocked"] = "Werbung wird nicht blockiert",
            ["WViewer downloads the free add-on uBlock Origin Lite (about 9 MB, GPL-3.0) from its page on GitHub and keeps it up to date. Continue?"] = "WViewer lädt die kostenlose Erweiterung uBlock Origin Lite (ca. 9 MB, GPL-3.0) von ihrer GitHub-Seite herunter und hält sie aktuell. Fortfahren?",
            ["Loading the ad blocker..."] = "Werbeblocker wird geladen...",
            ["The ad blocker could not be downloaded."] = "Der Werbeblocker konnte nicht heruntergeladen werden.",

            ["Open a website first, then the add-ons can be managed."] = "Öffne zuerst eine Website, dann lassen sich die Erweiterungen verwalten.",

            ["Ask to save when closing"] = "Beim Schließen nachfragen, ob gespeichert wird",
            ["Closing asks whether the changes are saved"] = "Beim Schließen wird gefragt, ob die Änderungen gespeichert werden",
            ["Closing drops the changes without asking"] = "Beim Schließen werden die Änderungen ohne Nachfrage verworfen",

            ["Extras"] = "Extras",
            ["Keeps the window above all other windows, also while you work in another program. With a preset the setting is kept with that preset; without one it applies to all windows."] = "Hält das Fenster über allen anderen Fenstern, auch wenn du in einem anderen Programm arbeitest. Mit einem Preset wird die Einstellung beim Preset gespeichert, ohne Preset gilt sie für alle Fenster.",
            ["On pages of YouTube, Twitch and Kick the player fills its view. Esc or the button of the player leads back to the page. With a preset the setting is kept with that preset; without one it applies to all windows."] = "Auf Seiten von YouTube, Twitch und Kick füllt der Player seine Ansicht. Esc oder die Schaltfläche des Players führt zurück zur Seite. Mit einem Preset wird die Einstellung beim Preset gespeichert, ohne Preset gilt sie für alle Fenster.",
            ["Blocks ads and their popups with the free add-on uBlock Origin Lite. It is downloaded once and kept up to date. Ads that are part of the video stream itself stay. The setting applies to all windows."] = "Blockiert Werbung und ihre Popups mit dem kostenlosen Add-on uBlock Origin Lite. Es wird einmal heruntergeladen und aktuell gehalten. Werbung, die Teil des Videostreams selbst ist, bleibt. Die Einstellung gilt für alle Fenster.",
            ["The title bar hides itself and comes back when the mouse rests at the top edge of the window, so the views get more room. With a preset the setting is kept with that preset; without one it applies to all windows."] = "Die Titelleiste blendet sich aus und kommt zurück, wenn die Maus am oberen Fensterrand ruht, so haben die Ansichten mehr Platz. Mit einem Preset wird die Einstellung beim Preset gespeichert, ohne Preset gilt sie für alle Fenster.",
            ["A maximized window also covers the taskbar of Windows instead of ending above it. With a preset the setting is kept with that preset; without one it applies to all windows."] = "Ein maximiertes Fenster verdeckt auch die Taskleiste von Windows, statt darüber zu enden. Mit einem Preset wird die Einstellung beim Preset gespeichert, ohne Preset gilt sie für alle Fenster.",

            ["View gaps"] = "Ansichtsabstand",
            ["The views are set apart by a thin gap"] = "Die Ansichten sind durch einen schmalen Abstand getrennt",
            ["The views touch each other and the window edge"] = "Die Ansichten berühren einander und den Fensterrand",
            ["A thin gap of 2 pixels separates the views from each other and from the window edge. Without it the views fill the whole window. With a preset the setting is kept with that preset; without one it applies to all windows."] = "Ein schmaler Abstand von 2 Pixeln trennt die Ansichten voneinander und vom Fensterrand. Ohne ihn füllen die Ansichten das ganze Fenster. Mit einem Preset wird die Einstellung beim Preset gespeichert, ohne Preset gilt sie für alle Fenster.",

            ["{0} (copy {1})"] = "{0} (Kopie {1})",
            ["{0} (copy)"] = "{0} (Kopie)",
            ["Duplicate"] = "Duplizieren",
            ["Edit…"] = "Bearbeiten…",
            ["In use"] = "In Benutzung",
            ["Last used"] = "Zuletzt benutzt",
            ["Name (A–Z)"] = "Name (A–Z)",
            ["Own order"] = "Eigene Reihenfolge",
            ["Sites: {0}"] = "Seiten: {0}",
            ["Sort presets"] = "Presets sortieren",
            ["Search presets"] = "Presets suchen",
            ["Edit preset"] = "Preset bearbeiten",
            ["Name"] = "Name",
            ["Layout"] = "Layout",
            ["Websites"] = "Webseiten",
            ["Add quick link"] = "Schnellzugriff hinzufügen",
            ["New quick link"] = "Neuer Schnellzugriff",
            ["Edit quick link"] = "Schnellzugriff bearbeiten",
            ["Address"] = "Adresse",
            ["Search quick links"] = "Schnellzugriffe suchen",
            ["Sort quick links"] = "Schnellzugriffe sortieren",
            ["Drag onto another view to swap them"] = "Auf eine andere Ansicht ziehen, um beide zu tauschen",
            // ---- Sites (quick links)
            ["Site name"] = "Name der Seite",
            ["Cancel"] = "Abbrechen",
            ["Load in a new window"] = "In neuem Fenster laden",
            ["Preset {0}"] = "Preset {0}",
            ["This is not a valid link."] = "Das ist kein gültiger Link.",
            ["Site added: {0}"] = "Seite hinzugefügt: {0}",
            ["Site saved: {0}"] = "Seite gespeichert: {0}",
            ["Site deleted: {0}"] = "Seite gelöscht: {0}",
            ["Edit presets"] = "Presets bearbeiten",
            ["Edit quick links"] = "Schnellzugriffe bearbeiten",
            ["Presets"] = "Presets",
            ["Quick links"] = "Schnellzugriffe",
            ["Save"] = "Speichern",
            ["Link and quick links"] = "Link und Schnellzugriffe",
            ["Close page"] = "Seite schließen",
            ["Paste or enter a link"] = "Link einfügen oder eingeben",
            ["Open"] = "Öffnen",
            ["Close settings"] = "Einstellungen schließen",
            ["Cover taskbar"] = "Taskleiste verdecken",
            ["The maximized window covers the taskbar"] = "Das maximierte Fenster verdeckt die Taskleiste",
            ["The maximized window ends at the taskbar"] = "Das maximierte Fenster endet an der Taskleiste",
            ["Hide title bar"] = "Titelleiste ausblenden",
            ["The title bar appears at the top edge of the window"] = "Die Titelleiste erscheint am oberen Fensterrand",
            ["The title bar is always visible"] = "Die Titelleiste ist immer sichtbar",
            ["Whole screen"] = "Ganzer Bildschirm",
            ["Inside the window"] = "Nur im Fenster",
            ["Close"] = "Schließen",
            ["Drop the link here"] = "Link hier ablegen",
            ["Swap positions"] = "Plätze tauschen",
            ["Edit site"] = "Seite bearbeiten",
            ["Delete site"] = "Seite löschen",
            ["Delete site \"{0}\"?"] = "Seite „{0}“ löschen?",
            ["The selected site could not be deleted."] = "Die gewählte Seite konnte nicht gelöscht werden.",
            ["The site could not be saved."] = "Die Seite konnte nicht gespeichert werden.",
            ["A site with this URL already exists."] = "Eine Seite mit dieser URL existiert bereits.",
            ["Site URL cannot be empty."] = "Die URL der Seite darf nicht leer sein.",
            ["Site data is missing."] = "Die Daten der Seite fehlen.",

            // ---- Stream overlay
            ["Browser view is not initialized."] = "Die Browseransicht ist nicht initialisiert.",
            ["Error while loading: {0}"] = "Fehler beim Laden: {0}",
            ["Error while initializing browser view: {0}"] = "Fehler beim Initialisieren der Browseransicht: {0}",

            // ---- Website window
            ["Enter a valid HTTP or HTTPS address."] = "Bitte eine gültige HTTP- oder HTTPS-Adresse eingeben.",

            // ---- Add-ons
            ["Installed add-ons"] = "Installierte Add-ons",
            ["Add folder"] = "Ordner hinzufügen",
            ["Install an unpacked add-on"] = "Ein entpacktes Add-on installieren",
            ["Enable"] = "Aktivieren",
            ["Disable"] = "Deaktivieren",
            ["Enable or disable the add-on"] = "Das Add-on aktivieren oder deaktivieren",
            ["Remove"] = "Entfernen",
            ["Remove the selected add-on"] = "Das gewählte Add-on entfernen",
            ["disabled"] = "deaktiviert",
            ["Select an unpacked add-on folder"] = "Ordner eines entpackten Add-ons wählen",
            ["Install browser add-on"] = "Browser-Add-on installieren",
            ["Install this add-on from the selected folder? It can access websites according to its permissions."] = "Dieses Add-on aus dem gewählten Ordner installieren? Es kann entsprechend seinen Berechtigungen auf Websites zugreifen.",
            ["The selected folder must contain a manifest.json file."] = "Der gewählte Ordner muss eine manifest.json enthalten.",
            ["The browser could not complete the add-on operation."] = "Der Browser konnte den Add-on-Vorgang nicht abschließen.",
            ["Remove \"{0}\"?"] = "„{0}“ entfernen?",

            // ---- URL checks
            ["URL cannot be empty."] = "Die URL darf nicht leer sein.",
            ["URLs should not contain spaces. Please remove spaces or encode them with %20."] = "URLs dürfen keine Leerzeichen enthalten. Bitte Leerzeichen entfernen oder mit %20 kodieren.",
            ["This looks like an email address. Use 'mailto:email@example.com' format."] = "Das sieht wie eine E-Mail-Adresse aus. Verwende das Format „mailto:email@example.com“.",
            ["This looks like a Windows file path. Use 'file:///C:/path/to/file' format."] = "Das sieht wie ein Windows-Dateipfad aus. Verwende das Format „file:///C:/pfad/zur/datei“.",
            ["The entered text is not a valid URL.\n\nEntered: {0}\n\n"] = "Der eingegebene Text ist keine gültige URL.\n\nEingegeben: {0}\n\n",
            ["Valid URL examples:"] = "Beispiele für gültige URLs:",

            // ---- Program
            ["WViewer is already running."] = "WViewer läuft bereits.",
            ["WViewer needs the Microsoft Edge WebView2 Runtime to show websites, but it is not installed."] = "WViewer braucht die Microsoft Edge WebView2-Runtime, um Websites anzuzeigen, sie ist aber nicht installiert.",
            ["Download it from:"] = "Download unter:",
            ["Then restart WViewer."] = "Starte WViewer danach neu."
        };
    }
}
