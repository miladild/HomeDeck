Output b.mp4
Set Shell "pwsh"
Set FontSize 24
Set Width 1280
Set Height 560
Set Padding 28
Set Framerate 25
Set TypingSpeed 45ms
Set Theme { "name": "HomeDeck", "black": "#1B1B1F", "red": "#E5484D", "green": "#46C28D", "yellow": "#FFD27A", "blue": "#7AA2F7", "magenta": "#A07CFF", "cyan": "#5ED1E6", "white": "#C9C9D1", "brightBlack": "#5E5E66", "brightRed": "#FF6B70", "brightGreen": "#6EE7B7", "brightYellow": "#FFE0A3", "brightBlue": "#9DB8FF", "brightMagenta": "#BBA3FF", "brightCyan": "#86E3F3", "brightWhite": "#ECECEF", "background": "#0C0C0E", "foreground": "#ECECEF", "selection": "#2A2A30", "cursor": "#A07CFF" }
Hide
Type "function prompt { 'PS> ' }; $env:Path = 'C:\Program Files (x86)\Android\android-sdk\platform-tools;' + $env:Path; Set-Location H:\work\HomeDeck; Clear-Host" Enter
Sleep 1s
Show
Sleep 600ms
Type "dotnet build src/HomeDeck.Client/HomeDeck.Client.csproj -c Release -f net10.0-android" Enter
Wait+Screen@10m /Build succeeded/
Sleep 1500ms
Type "cd src\HomeDeck.Client\bin\Release\net10.0-android" Enter
Sleep 800ms
Type "adb install -r com.homedeck.client-Signed.apk" Enter
Sleep 25s
Sleep 2500ms


