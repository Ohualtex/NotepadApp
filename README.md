# NotepadApp

NotepadApp is a Windows desktop app for keeping sticky notes. Write in independent post-it windows, find notes from a searchable list, and keep everything on your device.

## Screenshot

![NotepadApp in light mode with the notes list on the left and inactive and active sticky notes stacked on the right](docs/screenshots/notepadapp.png)

## Download for Windows

Open the [latest release](https://github.com/Ohualtex/NotepadApp/releases/latest). Under **Assets**, download the file ending in `-win-x64.zip`. Extract the entire ZIP, then open `NotepadApp.exe`. The package includes the .NET runtime.

## Run from source

Install the .NET 10 SDK on Windows. From the repository root, run

```powershell
dotnet run --project src/NotepadApp/NotepadApp.csproj
```

The app uses C#, Windows Forms, and the .NET standard library.

## Use the app

- Select **+** in the list or a post-it to create a note. The new note opens ready to type in the last used post-it color, even after restarting the app. The default color is lavender.
- Drag a post-it by its top bar and resize it from its edges. Each note remembers its own position and size. The top bar slides into view when the note gains focus and slides away when it loses focus. The formatting toolbar appears on the active note.
- Select a card to open its note or bring it forward. Hover over a card and select **⋯** to open, close, or delete the note.
- Cards are sorted by last edit and show up to five lines of content. The top-right corner shows the creation time for notes less than 24 hours old and the month and day for older notes.
- Scroll through the list with the mouse wheel or drag the thin scrollbar at the right edge.
- Drag the notes list by the empty space in the top bar and resize it from the edges. An outline previews the new size as you drag. The cards reflow when you release the mouse, and the list remembers its position and size.
- Closing the list leaves open notes on your desktop. Use **⋯ → Notes list** from a post-it to bring it back.
- Search by title or text with **Ctrl+F**. Matches are highlighted in the cards, including rich-text previews. When there are no matches, the list shows **No matching notes**. Clear the search with **×** or press **Esc** while the search box has focus.
- Use **Tab** and **Shift+Tab** to move between controls, and the arrow keys to move through the note list. The focus outline stays visible while moving the mouse or scrolling and clears on click.
- Use the formatting toolbar for bold, italic, underline, strikethrough, and bullets. Use the image icon to insert a picture at the cursor.
- Open **⋯** for note colors, **Notes list**, and **Delete note**.
- Open **Settings → General** to control delete confirmation. Under **Color**, choose **Light**, **Dark**, or **Use Windows theme**. The theme applies to the notes list and Settings, while each post-it keeps its own color.

## Local storage

Changes save automatically after a short pause.

To export a single note, open its card menu (**⋯**) and select **Export TXT**. Choose where to save its plain text as a UTF-8 file.

To export all notes, open **Settings → Other → Export all notes (.txt)**. The app writes all note titles and plain text to one UTF-8 file in last-edited order, including notes hidden by a search.

| File | Contents |
| --- | --- |
| `%LOCALAPPDATA%\NotepadApp\notes.json` | Note text, formatting, embedded images, colors, timestamps, and window positions and sizes |
| `%LOCALAPPDATA%\NotepadApp\settings.json` | Theme, delete confirmation, last used post-it color, and the notes list window position and size |

If the notes file cannot be read, NotepadApp reports the error and disables saving. Repair the file or move it to a backup location, then reopen NotepadApp.

## Project structure

| Path | Role |
| --- | --- |
| `src/NotepadApp/` | WinForms project, application entry point, and bundled assets |
| `src/NotepadApp/Features/Notes/` | Notes list, search, and window coordination. `NoteCardRenderer` measures and draws card previews. |
| `src/NotepadApp/Features/Editor/` | Post-it window and options panel. `NoteFormattingToolbar` manages formatting actions and button states. |
| `src/NotepadApp/Features/Settings/` | Settings screen |
| `src/NotepadApp/Models/` | Notes, window placement, and preferences |
| `src/NotepadApp/Storage/` | Local JSON storage and text export |
| `src/NotepadApp/RichText/` | Rich-text formatting, content loading, and image embedding |
| `src/NotepadApp/UI/` | Shared controls, keyboard focus, and theme palettes |
| `src/NotepadApp/Windows/` | Window movement, resizing, and taskbar integration |
| `docs/screenshots/` | Application screenshots |
| `.github/workflows/` | Windows packaging workflow |
