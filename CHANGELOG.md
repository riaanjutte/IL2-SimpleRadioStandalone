# Changelog

## IL2-SRS 1.0.6.0-beta.3

**Update the server for roster privacy and the client for local API privacy.** Close IL-2 before installing. Beta 1 and Beta 2 users can upgrade directly.

- Desktop and web servers: assigned callsigns, aircraft, and spawn airfields are now sent only to players on the same active coalition. Switching sides refreshes the roster. This protection is mandatory and works with existing clients. SRS still relies on the coalition reported by the client.
- Client: the local status API now shows friendly players and transmissions only. Neutral players and clients without a current game connection see only personal radio status. Active RCI controllers see their assigned side.
- Desktop and web servers: turn off **Allow Local Status API** (`ALLOW_LOCAL_STATUS_API=false`) to restrict updated clients to personal radio status. Older clients ignore this setting.
- Desktop server: a reconnect from the same address can replace a lingering connection without losing the player's server mute. A different address cannot take over that connection.

**Coming from Beta 1?** This build also includes Pilot Roster autostart, adjustable radio voice effects, the local status API, update source settings, and web server reliability fixes from Beta 2. See the [full changelog](https://github.com/riaanjutte/IL2-SimpleRadioStandalone/blob/v1.0.6.0-beta.3/CHANGELOG.md).

## IL2-SRS 1.0.6.0-beta.2

### Added

- Client: a local status API for overlays and other tools on the same PC. `GET http://127.0.0.1:4350/status` returns SRS's state as JSON: the connected players with their side and channels (and, for your own side, their callsign, aircraft and airfield from the Pilot Roster), your radios and what you are transmitting on, and who is heard on each radio. It is read-only and can't be reached from other computers, so a tool can read it without running as administrator. Change the port with `LocalStatusApiPort` in `global.cfg`, or set it to `0` to turn the API off. See [Local status API](https://srsforil2.com/contributing/local-status-api/).
- Client: Global Settings › **Update source** names the GitHub repository the update check and the AutoUpdater use, as `owner/name`. **Default** goes back to the build's own. The "Update available" prompt says where the update comes from. When that isn't the build's default, the settings and the prompt warn that the installer runs as administrator, and the AutoUpdater asks before it downloads anything. A build sets its default without code changes (`msbuild /p:SrsUpdateRepository=owner/name`), so a fork's release updates from the fork; upstream's builds keep upstream's repository.
- Client and AutoUpdater: a build can carry a suffix (`/p:SrsBuildSuffix=name.1`), such as a fork's build number. `1.0.6.0-name.2` is a newer stable build of 1.0.6.0, not a beta; `1.0.7.0-beta.1-name.1` is still a beta. Release tags may have a `client-` prefix before the version (`client-v1.0.6.0`).
- Client: Profile Settings has **Radio Voice Effect Strength**, from 10% to 100%, under the radio voice effect and clipping switches. Lower settings mix the radio sound with the clean voice and clip loud speakers less, so you can still tell SRS apart from Discord without anyone coming through unreadable. 100% is the effect as before and is the default. The microphone preview uses the same strength.
- Client: Controls has **Radio Voice Effect On / Off**, **Radio Voice Effect Stronger** and **Radio Voice Effect Weaker**. On / Off switches the effect without changing its strength, so it comes back at the level you chose; Stronger and Weaker move the strength by 10%. With text to speech on, SRS says the new setting, for example "Radio effect 60 percent". The Profile Settings switch and slider follow the key presses.
- Client: Controls has **Radio Voice Effect Strength (Axis)**, for a joystick axis or slider. The full travel covers 10% to 100% in 10% steps, and **Invert axis** swaps the ends. It works like the volume axes: the setting changes only when the axis moves, so the Settings slider and the Stronger / Weaker keys still work in between. If the effect is switched off when you move the axis, text to speech says so and gives the new strength once the axis stops.

### Changed

- Client: when a voice transmission reaches SRS but plays on none of your radios, `clientlog.txt` now says so, with the sender, the frequency it was sent on and your radios' frequencies. Before, nothing was logged, so a player who couldn't hear one person had nothing to go on. Each player is logged at most once every 10 seconds.

### Fixed

- AutoUpdater: running the Beta 2 updater directly now recognises a Beta 1 installation and offers the update, even though both builds have the same numeric file version.
- Client: **Autostart Roster Overlay** opens the Pilot Roster when SRS starts again. Since 1.0.4.8 it only opened after connecting to a server that provides roster data, so it looked as if the setting did nothing. Until you connect to such a server, the window says the roster is not available. (#21)
- Client: clicking **Rename** on a controls profile without changing the name no longer removes the profile and closes SRS, and changing only the capitals no longer deletes its key bindings.
- Client: creating, copying or renaming a controls profile to a name that is already in use is now refused. Before, the old profile was overwritten, and a profile named "global" replaced SRS's main settings.
- Client: a controls profile that can't be read is now kept as a `.cfg.bak` file and SRS tells you about it. Before, it was replaced with an empty one without a word.
- Web server: a client can only change itself. Before, any connection could rename another client or change its coalition or radios by naming its id, and anyone could send or receive voice as another client from anywhere. Now updates for another client's id are dropped, an id that is already connected is refused from another address, and voice and UDP pings for an id are only accepted from the address of the client that connected with it. A client that reconnects from the same address takes its id over and the old connection is closed. Banned addresses are kept off voice too. A player whose voice (UDP) leaves from another address than their connection, as on some mobile networks and VPNs, has no voice; the server log says so once per connection.
- Web server: a connection that sends more than 64 KB without finishing a message is closed. Before, the server kept everything it was sent until a line ended, so anyone who could reach the SRS port could use up its memory without ever registering. A client id longer than 22 characters is refused, and a name longer than 128 characters is cut.
- Web server: one client can no longer silence voice for everyone. A client whose radio state had no radios made the server fail on every voice packet it routed, without logging anything, so nobody heard anyone until that client left. A radio list that is missing, too short or has a radio missing is replaced with the radios a client starts with, before it is kept or sent to other clients.
- Web server: voice is always heard as the client that sent it. Before, a modified client could name another player as the speaker, so listeners saw that player transmitting, and it got past a listener's own mute in the Pilot Roster.
- Web server: **Export File** and **Pilot Roster JSON**, when set in the admin UI or through the API, must be a file inside the data directory, and the export file a `.json` one that is not a file the server or a plugin uses. Before, an API key with the write scope could make the server, which runs as SYSTEM as a Windows service, overwrite any file every 5 seconds or open any path. Values already stored keep working. For a file elsewhere, set `SRS_CLIENT_EXPORT_FILE_PATH` or `SRS_ASSIGNED_CALLSIGNS_JSON_FILE` where the server is started.
- Web server: the Docker image is built on .NET 10.0.16 with patched busybox, fixing the vulnerabilities scanners reported in busybox. The Windows build includes .NET 10.0.16 as well.

## IL2-SRS 1.0.6.0-beta.1

### Added

- Client: each player in the Pilot Roster has a mute button at the end of the row. Click it to stop hearing that player on every radio; the speaker turns red with a cross. Click again to hear them again. Mutes last until you close SRS.
- Client: the volume sliders on the radio overlay can follow a joystick axis, such as a throttle slider or rotary. Controls has **Radio 1 Volume (Axis)**, **Radio 2 Volume (Axis)** and **Intercom Volume (Axis)**: press **Set** and move the axis you want. If no axis moves within 5 seconds, or no game controller is connected, **Set** stops waiting and shows "No axis moved". Tick **Invert axis** if the volume goes the wrong way. The slider follows the axis whenever the axis moves, so you can still drag it with the mouse in between. Each axis sets the volume of its radio, whichever channel that radio is on. Any axis Windows lists for a game controller works: sticks, throttles, pedals, wheels, gamepads and knobs on button boxes. If SRS doesn't see a device, switch on **Allow More Input Devices** and restart SRS.
- Client: Controls has **Volume Up** and **Volume Down** for Radio 1, Radio 2 and the Intercom. Each press moves that radio's volume by 5%, so a key, a button or a rotary encoder that sends button presses can set the volume. A volume between steps, set with an axis or the slider, moves to the next whole step.
- The ⚙ button at the right end of the tab strip opens a layout editor for the main window: add, rename, delete and reorder tabs, move panels between tabs, put two panels side by side or give each its own row, and hide panels you don't use. **Reset layout** goes back to the default. Every row has a small arrow in its top-right corner that collapses or expands it, and SRS remembers which rows are collapsed. The window fits the tab shown: a tab with fewer panels, or with rows collapsed, makes it shorter, and full tabs such as Settings get your normal height back. You can still drag it smaller. The Classic theme keeps its fixed layout, with no ⚙ and only the Server and Overlays arrow.
- Settings › **VU Meter** has an **LED** choice: realistic LED bargraph meters with peak hold instead of the analogue dials. The Microphone and Speakers panels shrink to fit them.
- The radio overlay shows **IL-2 IS FULLSCREEN** when IL-2 is set to fullscreen, because the overlay can't appear over the game in that mode. Hover over it for how to fix it.
- Client: a **Text size** setting in Global Settings (100%, 110%, 120% or 130%) makes the text and controls larger, for high-resolution monitors. It applies at once to the main window, the layout editor, server settings, the profile dialog, telemetry diagnostics, the client list and the pilot roster. The radio overlay is not affected; resize it by dragging its corner.
- Pilot Roster: an airfield of `Air start` (or `Air spawn`, `In air`) shows as **AST**, so a server's roster file can mark pilots who spawned in the air. Before, it showed as `AIR`, the code for Airaines.
- Web server: **Integrations** post to Discord or send an HTTP request when something happens on the server, for example a pilot joining or the server starting. Conditions narrow them down, for example to one coalition, and messages are templates with a live preview. A Discord integration can keep updating one message, such as a pinned server status. Runs are queued, retried if allowed and listed under **Runs**. The REST API adds `/api/v1/integrations`.
- Web server: **plugins** add pages, API endpoints and event handling without changing the server. Integrations are the first plugin and are included in the Docker image and the Windows build. The **Plugins** page and `GET /api/v1/plugins` show what loaded. Copy other plugins into `plugins` in the data folder; only install plugins you trust.
- Web server: `SRS_TRUSTED_PROXIES` names the reverse proxy in front of the admin UI. Failed logins are then limited and logged per browser rather than for the proxy, and the login cookie is marked secure when the proxy serves HTTPS.

### Changed

- Client on Linux (Proton or Wine): `clientlog.txt` is much shorter. Three harmless Wine warnings (the microphone can't be unmuted, SRS uses its own audio resampler, and there are no text-to-speech voices) are now logged once per run instead of on every microphone start or announcement, and without stack traces.
- Client: panels are spaced evenly on every tab: the same small gap separates them from each other, from the tab strip and from the window edges, as on the Controls tab. Side-by-side panels no longer touch. The Settings scroll bar only appears when the tab doesn't fit.
- Client: the layout editor no longer blocks the main window, so you can keep using SRS while it is open. Pressing ⚙ again brings the open editor to the front.
- Client: in the layout editor, **Other panels** (formerly Hidden panels) also lists the panels on other tabs, so **Add to this tab** can bring a panel from any tab to the one selected. A panel taken from a pair leaves its partner on a row of its own.
- Client: a row of the main window can hold up to three panels. In the layout editor, **Join with row below** and **Split row** replace Pair and Unpair, and **Fit to content** makes a panel only as wide as its controls, leaving the rest of the row to its neighbours. Drag the gap between two panels to resize them; double-click it to make them equal again.
- Client: the Help & About panel fits its content like the other panels, so the Help tab is only as tall as its text and buttons. Before, it filled the window's full height. Only Controls still fills its tab.
- Client: panels in the military themes leave less empty space at the left and right of their content (8 units instead of 22), so controls in a narrow panel are cut off later. The Profile panel also lost its extra side margins.
- Client: in a narrow Audio Options panel the labels use all the width the switches don't need, so a long label is cut off much later. In RCI Controller the labels take only the width they need and the access-code box gets the rest.
- Client: the tabs at the top of the main window are more compact, with smaller lettering, and still fit their names in every language.
- Client: the main window can be made narrower, down to 400 pixels. The Settings labels share the width with their switches, the Controls table scrolls sideways when it doesn't fit, and the status bar moves its right-hand part to a second line.
- Client: the Combat Box RCI status moved from a box under Overlays to its own bar just above the status bar, so it shows on every tab. It appears only while connected to Combat Box (`srs.combatbox.net`). It uses the status bar's lamp and lettering.
- Server: a new `server.cfg` no longer gets an empty `[External AWACS Mode Settings]` section. It was left over from DCS-SRS and did nothing; IL-2 SRS takes each player's side from the game, and **Coalition Security** keeps the sides apart. An existing section is ignored.
- Client: removed leftover External AWACS Mode code from DCS-SRS, including a startup check for an AWACS overlay window that IL-2 SRS doesn't have.
- Web server: panels in the IL-2 SRS theme have worn paint, with scratches, grime and dirt along the edges, and the whole theme uses the panels' olive grey.
- Web server: confirmations such as "Saved Channel Limit." appear as a toast at the top of the page for a few seconds, instead of a line above the page content. Plugins can show them too.
- Web server: on a phone, the menu is a dropdown at the top of the page, and the Integrations pages show a card per item.
- Web server: changing the admin password signs out every browser that logged in with the old one.
- Web server: banning a client disconnects every client from that IP address, as banning the address directly already did.
- Web server: `Install-WindowsService.ps1` installs the server in `C:\Program Files\IL2-SRS\<service>` and keeps its data in `C:\ProgramData\IL2-SRS\<service>`, which only Administrators and SYSTEM can open. The service runs as SYSTEM and loads its program and plugins from these folders; in folders such as `C:\IL2-SRS\app`, any signed-in Windows user could change them. To update, run the new release's script. An existing install's data is copied to the new folder, except plugins you added yourself, which you copy again from their download. Delete the old folders once the service works, since the old data folder still holds the admin password.
- Web server: a plugin's background service that fails to start or stops with an error is logged, and the server keeps running without it. Before, a damaged `integrations.db` could stop the whole SRS server.
- Web server: changing an integration's URL needs its stored headers entered again or cleared, so a stored `Authorization` header is never sent to a new address.
- Web server: each integration keeps at most 1,000 runs waiting, and a run a service keeps asking to wait (HTTP 429) fails after an hour. Before, a busy event on a rate-limited service could grow `integrations.db` without limit.

### Fixed

- Client: the Pilot Roster's "only available on servers that provide Pilot Roster data" message is no longer cut off when the roster window was last short; the window grows to fit it.
- Client on Linux (Proton or Wine): your voice is sent again. Wine's audio resampler rejected the microphone format, so capture kept restarting and nothing was transmitted on radio or intercom, and the audio test stayed silent. SRS now switches to its own resampler when that happens.
- Client: the Profile panel's four buttons wrap onto a second line in a narrow panel, instead of being cut off at both ends.
- Client: a Classic theme written as `Theme="Classic"` (with quotes) in `global.cfg` now loads the full Classic look, instead of Classic colours on the military controls.
- Web server: an address that doesn't exist shows the **Page not found** page with a link to the dashboard, instead of an empty page.
- Web server: two bans added at the same moment could leave one of them out of the list checked when clients connect, until the next ban change.
- Web server: the Docker image is built on .NET 10.0.15 with patched openssl, zlib and musl, fixing the vulnerabilities scanners reported in .NET 10.0.12 and 10.0.14 (among them critical HTTP request smuggling issues), openssl, zlib and musl.
- Web server: the Windows download includes at least .NET 10.0.15, whichever .NET SDK builds it. Before, it shipped the runtime of the build machine's SDK, which could be an older patch with known vulnerabilities (10.0.14 for 1.0.5.1).

### Compatibility

- After updating the web server, log in to the admin UI again once.
- Integrations keep their own database in `plugin-data/integrations`. Back up the `keys` folder with `srs.db`: it encrypts the integrations' webhook addresses, and without it they have to be entered again.

## IL2-SRS 1.0.5.1

### Fixed

- Players who had switched on **RCI Controller mode** in Settings could not connect: SRS kept asking for an RCI access code. The mode is now hidden and ignored until SRS can check Combat Box RCI access codes, so these players connect as normal again.

### Changed

- The installer no longer shows a greyed-out telemetry checkbox. A short note now says SRS adds its address to each detected game's `startup.cfg` and keeps the other telemetry devices in it.

## IL2-SRS 1.0.5.0

### Highlights

- SRS reconnects by itself when the connection to the server drops: it plays the disconnect sound, shows **RECONNECTING** and keeps trying until the server is back.
- PTT no longer lags when a joystick or other device with a keybind on it disappears, for example when Thrustmaster T.A.R.G.E.T. takes it over.
- A **Classic** theme brings back the look of the original IL2-SRS 1.0.2.0, and users upgrading from 1.0.2.0 keep their settings and start in it.
- The Pilot Roster fits its height to the pilots listed and no longer lists tower, command or other radio bots.
- New web server (preview) for server administrators: run the IL2-SRS server in Docker or as a Windows service and manage it from the browser, with Allied and Axis channel names and a detailed event log. Thanks to Asken for contributing it.

### Added

- If the connection to the server drops because of a network problem, SRS now plays the disconnect sound, shows **RECONNECTING** and reconnects by itself: after 2, 5 and 10 seconds, then every 30 seconds until it is back. Press **Cancel** to stop trying. Being kicked or banned, or the server shutting down, is not retried.
- A **Classic** theme in **Settings > Theme** that looks like the original IL2-SRS 1.0.2.0 client: plain light windows with a steel-blue title bar, standard controls and a flat grey radio overlay. Restart SRS when asked to finish switching to or from Classic. Like 1.0.2.0, the window is a fixed 550 x 610 with **Favourites** on its own tab; the other themes keep their layout.
- Bind **Mute / Unmute Radio 1** and **Mute / Unmute Radio 2** in the Controls tab to mute or unmute a specific radio, whichever radio is selected.
- Right-click the Pilot Roster and choose **Fit height to pilots** to turn automatic fitting back on after resizing the window yourself.
- **RCI Controller mode** for Combat Box RCI officers, under **Settings > RCI Controller**, lets an officer use SRS without IL-2 using a personal access code from the Combat Box RCI dashboard. It is not active yet: until the dashboard issues codes, SRS reports that it cannot check them.
- New web server (preview): the IL2-SRS server can run in Docker or as a Windows service and is managed from the browser, with a dashboard, client administration (mute, kick, ban with reason and duration), settings, channel names, a ban list, an event log and a REST API with read and write API keys. An existing `server.cfg` and `banned.txt` are imported on first start. Download `IL2-SRS-Server-Web-1.0.5.0-win-x64.zip` from this release, or use the `asken/il2-srs-server:preview` Docker image. The Windows server window remains available.
- Web server: channel names can differ between Allies and Axis. An Allied or Axis name replaces the shared name for that coalition; pilots see their own coalition's names once spawned. ([#4](https://github.com/riaanjutte/IL2-SimpleRadioStandalone/issues/4))
- Web server: every event has a type and details; the **Event Log** page filters by type and shows each event's details, and the log also records name changes, coalition changes and radio retuning. The API adds `type` and `client` filters to `/api/v1/events` and lists types at `/api/v1/event-types`.
- Web server: an **IL-2 SRS** theme that matches the client's grey equipment-panel look.

### Changed

- The Pilot Roster fits its height to the pilots listed, growing or shrinking as pilots join or leave. Once you resize it by dragging its edge, it keeps your size.
- The Pilot Roster no longer lists tower, command and other radio bots, whatever their names: when the server allows a second radio, a client with nothing on Radio 2 is not a pilot. It also leaves out the server's **Priority Transmitters** and the built-in `Airfield` and `Command` names.
- The installer and auto-updater update SRS in the folder where it is already installed, instead of moving it to `C:\Program Files\IL2-SimpleRadio-Standalone`.
- Upgrading from the original IL2-SRS 1.0.2.0 (or earlier): the installer explains what will happen before it starts, keeps your settings, and starts SRS with the Classic theme and in English.
- RCI controllers no longer appear as pilots in the Pilot Roster; the RCI status panel shows them.
- Web server forms show what is wrong next to the field, and an open admin page reloads within seconds after the server restarts.

### Fixed

- PTT no longer lags when a device with a keybind on it disappears, for example a joystick taken over by Thrustmaster T.A.R.G.E.T. SRS used to slow every keybind check, including the keyboard, to about one a second while the device was missing.
- The intercom and radio audio channel balance sliders now move the sound steadily from left to right. Before, the inner half of each side worked backwards. Check your balance settings after updating.
- The buttons at the bottom of the **Help** tab no longer get cut off in a narrow window.

### Compatibility

- Existing clients and servers remain compatible. The client changes do not require a server update.
- Allied and Axis channel names need both the web server and the client from this release. Older clients, and the Windows server window, use the shared channel names.
- The web server upgrades its database (`srs.db`) on first start. An older web server can still open it.
- The web server event log now records many more events and keeps at most 100,000, so on a busy server bans and logins may be removed before 30 days. Raise `SRS_EVENT_MAX_ROWS` to keep more.

## IL2-SRS 1.0.5.0-beta.4

### Changed

- If the connection to the server drops because of a network problem, SRS now plays the disconnect sound, shows **RECONNECTING** and reconnects by itself: after 2, 5 and 10 seconds, then every 30 seconds until it is back. Press **Cancel** to stop trying. Before, SRS went quiet without warning and you had to notice and press Connect again. Being kicked or banned, or the server shutting down, is not retried.

## IL2-SRS 1.0.5.0-beta.3

### Added

- A **Classic** theme in **Settings > Theme** that brings back the look of the original IL2-SRS 1.0.2.0 client: plain light windows with a steel-blue title bar, standard controls, thin VU bars and light status panels, and a flat grey radio overlay with a green-on-black display. Restart SRS when asked to finish switching to or from Classic. 3D effects, weathering and the VU meter style don't apply to Classic and are greyed out while it is selected; your settings for them are kept. Like 1.0.2.0, the window is a fixed 550 x 610 with the General tab in one column and **Favourites** on its own tab; the other themes keep their layout and remember their own window size. The overlay layout is the same in every theme.
- Upgrading from the original IL2-SRS 1.0.2.0 (or earlier): the installer now explains what will happen before it starts, keeps your settings, and starts SRS with the Classic theme and in English. Settings you already have from a newer version are never changed.
- **RCI Controller mode** for Combat Box RCI officers, under **Settings > RCI Controller**. It lets an officer use SRS without IL-2: SRS uses the codename from the officer's personal access code (shown to pilots as `CODENAME___RCI`), takes the coalition from the code instead of IL-2, and stays on the Combat Box server. Access codes are issued and signed by the Combat Box RCI dashboard; SRS only holds the public key needed to check them. The first time the mode is used, SRS offers an **RCI Controller** profile with Radio 1 in the left ear and Radio 2 in the right.
- The web server's event log now also records pilots changing their name or coalition and retuning or turning off a radio (reported once the radio has settled, so turning the dial through several channels is one event). A radio event names the channel as the pilot's coalition sees it.
- Every web server event now has a type, such as `client.connected` or `admin.client_banned`, and details such as the client, IP address, ban or setting. On the **Event Log** page you can filter by type and click an event to see its details. The API's `/api/v1/events` gains `type` and `client` filters and returns each event's type and details, and `/api/v1/event-types` lists the types and their fields.

### Changed

- An RCI controller no longer counts itself as a friendly RCI, so its own channel 1 is not renamed "RCI Control".
- RCI controllers no longer appear as pilots in the Pilot Roster; the RCI status panel shows them instead.
- Web server forms (login, API keys, bans and settings) show what is wrong next to the field, instead of a browser pop-up.
- After the web server restarts, an open admin page notices within seconds and reloads, instead of retrying less and less often.

### Fixed

- The buttons at the bottom of the **Help** tab no longer get cut off in a narrow window, including the default window size and the Classic theme. They move onto two rows when one row does not fit.
- PTT no longer lags when a device with a keybind on it disappears, for example a joystick taken over by Thrustmaster T.A.R.G.E.T. While the device was missing, SRS read the name and product ID of every input device from DirectInput on every PTT check, which slowed checks to about one a second for every keybind, including the keyboard. It now reads each device once. The "PTT input polling took" warning in the log also names the keybinds whose device is missing.

### Compatibility

- The web server upgrades its database (`srs.db`) on first start to store each event's type and details. Events recorded before the upgrade keep their message but have no type. An older web server can still open the upgraded database.
- The event log now records many more events (every radio retune, name change and coalition change). It still keeps at most 100,000 events, so on a busy server older events, including bans and logins, may be removed before 30 days. Raise `SRS_EVENT_MAX_ROWS` to keep more.
- The API's events list has a new `radio` category, and each event has new `type`, `clientGuid` and `payload` fields. Existing fields are unchanged.

## IL2-SRS 1.0.5.0-beta.2

### Added

- Right-click the Pilot Roster and choose **Fit height to pilots** to turn automatic fitting back on after resizing the window yourself.
- The web server's theme button now also offers an **IL-2 SRS** theme that matches the client's grey equipment-panel look, alongside Desktop, Light and Dark.
- Channel names can now differ between Allies and Axis (web server only). The **Channel Names** page has Shared, Allies and Axis columns; an Allied or Axis name replaces the shared name for that coalition, and a blank one uses the shared name. Pilots see their own coalition's names once spawned, and the shared names in the lobby. The REST API adds `GET` and `PUT /api/v1/channel-names/allies` and `/axis`. Clients from before this release show only the shared names. ([#4](https://github.com/riaanjutte/IL2-SimpleRadioStandalone/issues/4))

### Changed

- The web server no longer draws a focus outline around the page heading in any theme. Screen readers still move to the heading when you open a page.

### Fixed

- The Pilot Roster fits its height to the pilots listed again after updating. In 1.0.5.0-beta.1, any roster height saved by an earlier version was treated as a size you had chosen, which turned automatic fitting off for most existing users. Only dragging the roster's edge now turns it off.
- The intercom and radio audio channel balance sliders now move the sound steadily from left to right. Previously the inner half of each side worked backwards, so a slider set slightly left played mostly in the right ear and vice versa, and only the outer half moved the sound the expected way. Check your balance settings after updating: positions between the centre and halfway now sound on the side the slider points to.

### Compatibility

- Existing clients and servers remain compatible. The client changes do not require a server update.
- Allied and Axis channel names need both the web server and the client from this release. Older clients, and the Windows server window, use the shared channel names.
- The web server upgrades its database (`srs.db`) on first start to store Allied and Axis channel names. An older web server can still open the upgraded database, but ignores those names.

## IL2-SRS 1.0.5.0-beta.1

### Added

- New web server (preview): the IL2-SRS server can now run in Docker or as a Windows service and is managed from the browser. It includes a dashboard, client administration (mute, kick, ban with reason and duration), settings, channel names, a ban list, an event log of admin actions and client connections, and a REST API with read and write API keys. Settings can be fixed from environment variables. An existing `server.cfg` and `banned.txt` are imported on first start. The Windows server window remains available. Download the self-contained Windows build, `IL2-SRS-Server-Web-1.0.5.0-beta.1-win-x64.zip`, from this release, or use the `asken/il2-srs-server:preview` Docker image. See **Web server (Docker and Windows service)** in the server administrator guides. Thanks to Asken for contributing it.
- Bind **Mute / Unmute Radio 1** and **Mute / Unmute Radio 2** in the Controls tab to mute or unmute a specific radio, whichever radio is currently selected.

### Changed

- The Pilot Roster now fits its height to the pilots listed, growing or shrinking as pilots join or leave while staying on screen. Once you resize the roster by dragging its edge, it keeps your chosen size and stops fitting automatically, including after restarting SRS.
- If you had already resized the Pilot Roster in an earlier version, SRS keeps that size and does not fit the roster automatically.
- The installer and auto-updater now default to the folder where SRS is already installed, so an installation in a custom folder is updated in place instead of moving to `C:\Program Files\IL2-SimpleRadio-Standalone`. You can still choose a different folder before installing. Installations inside an IL-2 game folder continue to default to the recommended location.

### Compatibility

- Existing clients and servers remain compatible. The client changes do not require a server update.
- The new web server is optional. It accepts current clients on the same port and protocol and can replace the Windows server.

## IL2-SRS 1.0.4.12

### Added

- Bind **Toggle Pilot Roster** and **Toggle Client List** in the Controls tab to show or hide those windows without returning to the main window.

### Fixed

- The installer now removes a leftover `DCS-SR-Common.dll` from older installations. That file could override the updated client's bundled code, leaving the title at 1.0.4.11 and repeatedly offering the 1.0.4.12 update.
- Microphone capture now attempts to recover automatically after a Windows audio device or endpoint reset, reducing cases where reconnecting to the server was needed to restore outgoing voice.
- The Pilot Roster and Client List keep their chosen position and size when toggled. Roster updates no longer resize the window or pull it away from the screen edge.
- Pilot Roster filtering now hides Korea's UN and CF command and airfield service accounts even when their names contain extra or invisible whitespace.
- SRS remembers pilot names separately for Great Battles and Korea and sends the appropriate name promptly when switching games. Each game must have supplied a player-name telemetry event at least once with this version running.

### Compatibility

- Existing SRS servers remain compatible; no server update is required for these client-side changes.

## IL2-SRS 1.0.4.11

### Fixed

- The Pilot Roster now recognizes IL-2 Korea's UN and CF command and airfield service accounts. They no longer appear as unassigned pilots with missing callsigns, while real player names remain visible.

### Compatibility

- Updated clients remain compatible with existing SRS servers. Server owners do not need to update for this client-side fix.

## IL2-SRS 1.0.4.10 hotfix

### Fixed

- The installer, client startup checks, and Telemetry Diagnostics now recognize Steam's `IL2Series` folder and identify Korea by `IL2Series.exe`. Steam app manifests provide a fallback for differently named installation folders.

### Updating

- Close IL-2 Great Battles and IL-2 Korea before installing the update.
- If Steam Korea was previously not detected, update SRS and run **Help > Telemetry Diagnostics** while the game is closed, then restart Korea.
- Existing clients and servers remain compatible. Server owners do not need to update for this detection fix.

## IL2-SRS 1.0.4.9 community update

### Highlights

- Pilot Roster data can now show each player's spawn airfield using recognizable three-letter codes when supplied by the server.
- Radio and roster displays are more compact, leaving more room for useful pilot information.
- Installation failures caused by a damaged IL-2 configuration or a running game now provide clearer recovery guidance without blocking the SRS binaries unnecessarily.

### Added

- Pilot Roster data can now include each player's current sortie spawn airfield, displayed in a sortable FLD column when supplied by the server.
- Added a case-insensitive alias table covering known Great Battles airfields, including operational and historical name variants.

### Changed

- Radio overlay displays now use compact channel labels such as `#3` instead of `CHN 3` when the server has not supplied a custom channel name.
- Pilot Roster radio columns now show compact channel numbers without the redundant `CHN` prefix.
- The R1 and R2 columns now fit their header widths, leaving more room for pilot and vehicle information.
- Pilots without an assigned callsign now show `Req. Callsign` in the vehicle column so they are easy to identify.
- Pilot Roster airfields now use stable three-letter codes; hovering a code shows the complete name supplied by the server.

### Fixed

- The installer now checks active and duplicate legacy installation folders for `whitelist.txt` and `blacklist.txt` on every update, merging missing entries into `%AppData%\IL2-SRS` even when the original one-time configuration migration has already completed.
- The Pilot Roster now uses the working area of the monitor it is currently on when automatically fitting its height, preventing roster updates from moving it back to the primary monitor.
- A damaged or missing IL-2 `startup.cfg` now produces a prominent telemetry-repair warning without preventing the SRS binaries from being installed or updated.
- If IL-2 is running during an update, the installer now displays a dedicated warning with prominent instructions to close the game and retry.

### Compatibility

- Updated clients and servers remain compatible with `1.0.4.8` installations.
- The updated server is required to distribute spawn-airfield data, and clients must use `1.0.4.9` to display it.

### Validation

- Built `IL2-SimpleRadioStandalone.sln` Release/x64 successfully.
- Ran `IL2-SR-CommonTests` Release/x64: 204/204 passed.

## IL2-SRS 1.0.4.8 community update

### Highlights

- One SRS installation now supports both IL-2 Great Battles and IL-2 Korea, with user configuration stored safely under `%AppData%\IL2-SRS` and conservative migration of older installations.
- Telemetry setup and repair now checks every detected Great Battles and Korea installation, preserves read-only files and unrelated settings, and includes firewall and IL2WinWing compatibility diagnostics.
- Added three independently configurable Common PTT inputs, improved auto-connect reliability, and disabled radio channel buttons that exceed the server's configured channel limit.
- Pilot Roster support is now available to any server that supplies compatible roster data, with sortable columns and improved in-game overlay behavior.
- Servers can provide names for all 25 radio channels and optionally append majority squad tags to channels above channel 2.
- Added optional receive-collision effects for overlapping transmissions and server-side priority transmitters, while retaining compatibility with clients that do not support the effect.
- Redesigned the server application with White and Dark themes, live Server Health information, and an integrated searchable Client Administration view.

### Added

- Added backup-first detection and consolidation of duplicate SRS installations while preserving profiles, bindings, favourites, and presets.
- Added safe telemetry backup, repair, and Windows Firewall diagnostics for UDP port 4322.
- Added guided IL2WinWing compatibility repair using separate telemetry and SimApp Pro forwarding ports.
- Added rotating known-good `startup.cfg` recovery backups and an opt-in restore prompt for missing, empty, or incomplete files.
- Added Pilot Roster server capability detection and a server-administrator integration guide.
- Added click-to-sort Pilot Roster columns.
- Added configurable server channel names for channels 1-25 and optional squad channel labels.
- Added opt-in radio collision effects for simultaneous transmissions and configurable priority-transmitter names.
- Added persistent White and Dark server themes, a verified Server Health panel, and integrated Client Administration with search, coalition filtering, sorting, mute, kick, and ban controls.

### Changed

- Moved user settings to `%AppData%\IL2-SRS` so application updates and install-folder changes do not separate users from their configuration.
- Expanded startup telemetry checks to cover all detected Great Battles and Korea installations.
- SRS now owns UDP telemetry port 4322 exclusively and warns when a running IL2WinWing configuration conflicts with it.
- Pilot Roster availability is now advertised by the connected server instead of being restricted to Combat Box.
- Radio overlay channel labels, tooltips, spoken announcements, and Server Settings use server-provided names when available.
- Channel 1 keeps its server-provided name unless a friendly RCI is on duty, when it displays `RCI Control`.
- The radio overlay's top-left screw now connects to the selected server and briefly shows green action feedback.
- Server settings are completed automatically in `server.cfg` while preserving existing values.
- Replaced server ON/OFF buttons with compact switches and moved service controls into a fixed footer.
- Server Health excludes configured automated radio accounts from the human client count.

### Fixed

- Fixed stable clients repeatedly offering and reinstalling the same stable version.
- Fixed an auto-connect race when IL-2 telemetry arrived while the SRS server connection was still being established.
- Prevented unsafe `startup.cfg` changes while IL-2 is running, partial writes, and loss of unrelated settings or file encoding.
- Prevented telemetry repair from turning an empty or truncated `startup.cfg` into a telemetry-only configuration.
- Fixed stale coalition and vehicle state after returning to the neutral lobby or changing missions.
- Prevented unconfigured Pilot Roster sources from delaying server synchronization and stopped server-only paths and RCon credentials from being sent to clients.
- Fixed the Pilot Roster losing its in-game topmost state and retaining stale callsign data across missions.
- Fixed microphone capture and Audio Preview failures under Wine when unsupported endpoint-volume APIs are encountered.
- Removed a development-only server loopback that could return a sender's own transmission.
- Improved live Client Administration filtering and numeric radio-channel sorting.

### Compatibility

- Existing IL2-SRS clients remain able to connect to a `1.0.4.8` server.
- Updated clients are required to display channel names and locally render receive-collision effects.
- Receive-collision effects and squad channel labels are disabled by default and can be enabled by server owners.

### Validation

- Built `IL2-SimpleRadioStandalone.sln` Release/x64 successfully.
- Ran `IL2-SR-CommonTests` Release/x64: 185/185 passed.

## IL2-SRS 1.0.4.8-beta.10 community update

### Added

- Server owners can assign optional radio channel names in a dedicated per-channel editor or `[Channel Names]` section.
- Named channels appear on the radio overlay, in channel-button tooltips, spoken channel announcements, and the client Server Settings window.
- Server owners can optionally enable majority squad tags on channel names above channel 2.
- The server application now has persistent White and Dark themes with an immediate theme toggle.
- Added a live Server Health panel showing service state, uptime, clients, UDP voice links, recent transmitters, and process memory.
- Added a searchable, coalition-filtered Client Administration table with sortable pilot, callsign, radio, voice-link, and mute columns.

### Changed

- Radio overlay buttons above the server's configured channel limit are now disabled and greyed out.
- The server window includes a Channel Names editor with one field per channel.
- Majority squad channel labels are opt-in and controlled by the server.
- Moved Server Health to an always-visible header, including the server port, and moved the server and client-administration commands into a fixed footer.
- The footer server action is now red for **Stop Server** and green for **Start Server**, with white text for clear state recognition.
- Replaced binary server-setting buttons with compact ON/OFF sliders.
- Client Administration now updates rows in place so sorting, selection, and scroll position remain stable as clients update.
- Client Administration now expands from the right side of the main server window instead of opening a separate window.
- Stopping the server or closing the server application now requires explicit confirmation, with **No** selected by default.

### Fixed

- The server window title and startup log now include the full beta tag instead of showing only the base protocol version.
- Channel names are stored as independent numbered settings so one malformed name cannot affect other channels or older clients.
- Removed a development-only server loopback that could return a sender's own transmission when a Debug server executable was deployed.
- Server Health now verifies both the TCP control listener and UDP voice listener, with distinct startup and degraded states.
- Client Administration now reapplies active filters and sorting when live radio or voice-link data changes.
- Client Administration radio columns now sort channels numerically instead of alphabetically.

### Compatibility

- Updated clients and servers remain compatible with other `1.0.4.8` builds.
- Older clients can connect to an updated server but continue to display numeric channel labels.

### Validation

- Built `IL2-SimpleRadioStandalone.sln` Release/x64 successfully.
- Ran `IL2-SR-CommonTests` Release/x64: 175/175 passed.

## IL2-SRS 1.0.4.8-beta.9 community update

### Added

- Added three independently configurable Common PTT input slots, each with its own optional modifier.

### Changed

- Pressing any configured Common PTT input now transmits through the currently selected radio.
- Existing Common PTT bindings are preserved automatically as the first PTT input.

### Fixed

- Prevented microphone capture and Audio Preview from closing the client under Wine when per-channel endpoint-volume APIs are unavailable.

### Compatibility

- Updated clients and servers remain compatible with other `1.0.4.8` builds.
- No server configuration changes are required for this update.

### Validation

- Built `IL2-SimpleRadioStandalone.sln` Release/x64 successfully.
- Ran `IL2-SR-CommonTests` Release/x64: 149/149 passed.

## IL2-SRS 1.0.4.8-beta.7 community update

### Added

- Telemetry Diagnostics can now configure IL2WinWing for reliable use alongside SRS with one explicit repair action.
- SRS warns when a running IL2WinWing installation has conflicting telemetry or SimApp Pro port settings.

### Changed

- IL2WinWing compatibility repair assigns separate telemetry ports to SRS and IL2WinWing, restores the standard SimApp Pro forwarding port, and updates every detected IL-2 Great Battles and IL-2 Korea `startup.cfg`.
- Compatibility repairs create `.il2srs.bak` backups, preserve read-only attributes and unrelated settings, and refuse to guess when multiple inactive IL2WinWing installations are found.
- SRS now owns UDP telemetry port 4322 exclusively instead of allowing unreliable shared-port delivery.

### Fixed

- Prevented intermittent IL-2 telemetry loss when SRS and IL2WinWing were both configured to listen on UDP port 4322.
- Detects the separate case where IL2WinWing receives IL-2 telemetry but forwards vibration data to the wrong SimApp Pro port.

### Compatibility

- Updated clients and servers remain compatible with other `1.0.4.8` builds.
- No server configuration changes are required for this update.

### Validation

- Built `IL2-SimpleRadioStandalone.sln` Release/x64 successfully.
- Ran `IL2-SR-CommonTests` Release/x64: 146/146 passed.

## IL2-SRS 1.0.4.8-beta.6 community update

### Changed

- The server now adds every missing persistent setting to `server.cfg` during startup while preserving existing values.

### Fixed

- Returning to spectator or the neutral lobby now clears the previous coalition and vehicle state, preventing Pilot Roster data from carrying over from the previous mission.
- Server-only Pilot Roster paths and RCon credentials are no longer synchronized to clients.

### Removed

- Removed the experimental neutral-lobby music feature after beta testing showed that continuous streaming did not fit SRS's short-transmission audio pipeline reliably.

### Compatibility

- Updated clients and servers remain compatible with other `1.0.4.8` builds.
- Users who installed the original Beta 6 build must reinstall this replacement because both builds use the same version number.

### Validation

- Built `IL2-SimpleRadioStandalone.sln` Release/x64 successfully.
- Ran `IL2-SR-CommonTests` Release/x64: 140/140 passed.

## IL2-SRS 1.0.4.8-beta.5 community update

### Added

- Telemetry Diagnostics now checks whether Windows Firewall allows the SRS client to receive IL-2 telemetry on UDP port 4322.
- SRS creates a byte-identical `startup.cfg.il2srs.bak` before its first telemetry configuration change.

### Changed

- Automatic telemetry repair is deferred while IL-2 Great Battles or IL-2 Korea is running, with clear instructions shown to the user.
- Telemetry configuration updates now preserve the original file encoding, byte-order-mark state, and read-only attribute.
- Server-side Pilot Roster JSON integration is disabled until a server administrator explicitly configures a data file path.

### Fixed

- Prevented SRS and IL-2 from writing `startup.cfg` concurrently during game startup.
- Telemetry repair now aborts if `startup.cfg` changes during the operation and uses atomic file replacement to avoid partial files.
- New server configurations no longer attempt to access an unintended remote Pilot Roster path, preventing delayed or timed-out client synchronization.

### Compatibility

- Updated clients and servers remain compatible with other `1.0.4.8` builds.
- Existing server administrators can continue using Pilot Roster JSON by explicitly configuring `ASSIGNED_CALLSIGNS_JSON_FILE`.

### Validation

- Built `IL2-SimpleRadioStandalone.sln` Release/x64 successfully.
- Ran `IL2-SR-CommonTests` Release/x64: 134/134 passed.

## IL2-SRS 1.0.4.8-beta.4 community update

### Added

- Pilot Roster columns can now be sorted by clicking their headers. Clicking the same header again reverses the order.
- Added a configurable priority-transmitter allowlist, initially containing the four Combat Box Radio bot names.

### Changed

- Radio channel columns in the Pilot Roster sort numerically, with unavailable values kept at the end.
- Priority-transmitter audio remains clear while overlapping ordinary transmissions on the same channel are withheld by the server.

### Fixed

- Fixed an auto-connect race where an IL-2 telemetry update could try to use the SRS TCP connection before it had finished connecting.
- Duplicate connection attempts and stale callbacks from cancelled attempts can no longer disrupt a newer connection.

### Compatibility

- The priority-transmitter feature is server-side and does not require changes to the Combat Box Radio bot.
- Updated clients and servers remain compatible with older `1.0.4.8` installations.

### Validation

- Built `IL2-SimpleRadioStandalone.sln` Release/x64 successfully.
- Ran `IL2-SR-CommonTests` Release/x64: 122/122 passed.

## IL2-SRS 1.0.4.8-beta.3 community update

### Added

- Added an experimental radio collision effect for simultaneous transmissions on the same frequency and modulation.
- Added server-side overlap detection and backward-compatible signaling so updated receiving clients can render collisions locally.
- Added an `RX Collision Effects` server setting. It is disabled by default while the effect is tested and tuned.

### Changed

- Colliding transmissions now use flutter, brief dropouts, noise, and controlled distortion instead of mixing cleanly.
- Intercom remains unaffected by radio collision processing.
- Increased the server window height and placed `RX Collision Effects` directly below `Realistic TX Behaviour`.

### Compatibility

- Updated clients and servers remain compatible with older `1.0.4.8` installations.
- Older clients can connect to updated servers but will continue to hear normally mixed audio.
- The effect requires an updated server with `RX Collision Effects` enabled and an updated receiving client.

### Validation

- Built `IL2-SimpleRadioStandalone.sln` Release/x64 successfully.
- Ran `IL2-SR-CommonTests` Release/x64: 114/114 passed.
- Visually verified the updated server layout without a vertical scrollbar.

## IL2-SRS 1.0.4.8-beta.2 community update

### Added

- Added Pilot Roster support for any updated SRS server that provides compatible roster JSON data.
- Added a Pilot Roster server guide covering configuration, JSON structure, updates, and troubleshooting.

### Changed

- The server now advertises Pilot Roster availability after successfully loading its configured roster data, and broadcasts changes when that availability changes.
- The client now opens and auto-starts the Pilot Roster based on the server-advertised capability instead of restricting it to Combat Box.
- Updated the unavailable message to explain that Pilot Roster data must be provided by the connected server.

### Fixed

- Fixed the Pilot Roster not remaining above IL-2 or disappearing with the main SRS window.
- Fixed an Auto Updater downloaded from a beta release not following the beta release channel when updating a stable installation.

### Validation

- Built `IL2-SimpleRadioStandalone.sln` Release/x64 successfully.
- Ran `IL2-SR-CommonTests` Release/x64: 107/107 passed.

## IL2-SRS 1.0.4.8-beta.1 community update

### Added

- Added a single-install setup flow that clearly explains one SRS installation supports both IL-2 Great Battles and IL-2 Korea.
- Added detection and backup-first consolidation of older duplicate SRS installations while preserving profiles, key bindings, favourites, and radio presets.

### Changed

- Moved user settings, profiles, key bindings, favourites, and presets to %AppData%\IL2-SRS so updates and application-folder changes no longer separate the client from its configuration.
- Expanded startup and Help-tab telemetry checks to verify and automatically repair every detected Great Battles and Korea installation.
- Improved handling of read-only startup.cfg files by temporarily removing the read-only attribute when repair is required and restoring it afterwards.
- Updated installer guidance to recommend one application copy in C:\Program Files\IL2-SimpleRadio-Standalone, outside the game folders.

### Notes

- Existing settings are migrated conservatively. Files already present in %AppData%\IL2-SRS are not overwritten, and conflicting legacy files are retained in migration backups.
- This is a beta release intended to validate migration and installation behavior across varied existing setups before the stable 1.0.4.8 release.

## IL2-SRS 1.0.4.7 community update

### Added

- Added preliminary IL-2 Korea support for client-side game detection, overlay focus, telemetry setup, and Help tab telemetry diagnostics.
- Added telemetry diagnostics for detecting third-party telemetry port conflicts, starting with IL2WinWing, across detected Great Battles and Korea installs.
- Added an Active Squad Ops summary at the top of the Combat Box Pilot Roster to highlight friendly squad groups operating on shared channels.
- Added a Help tab "What's New in this version" link that opens the GitHub release notes for the running build.
- Added logging-only incoming audio quality diagnostics to help identify causes of choppy received audio without changing audio behavior.
- Added a new `Restart SRS` keybinding on the Controls tab for quickly restarting the client when audio or device state gets stuck.

### Changed

- New server configurations now enable the second radio by default.
- Improved startup telemetry repair warnings when IL-2 is already running and repaired settings require a game restart.
- Added Help tab guidance for radio overlays and exclusive fullscreen limitations.
- The server now treats player name changes as roster-relevant updates so connected clients refresh roster data more reliably.

### Fixed

- Fixed stale connection-error state that could remain visible after a successful reconnect.
- Fixed the admin relaunch path so the original non-admin client exits before initializing audio/network state, reducing duplicate local SRS instances and port conflicts.

### Notes

- IL-2 Korea support is preliminary. It has been verified with Korea telemetry once spawned, but broader multiplayer, server, intercom, and Steam-version behavior may still need follow-up fixes.

## IL2-SRS 1.0.4.7-beta.3 community update

### Added

- Added logging-only incoming audio quality diagnostics to help identify causes of choppy received audio without changing audio behavior.
- Added a new `Restart SRS` keybinding on the Controls tab for quickly restarting the client when audio or device state gets stuck.

### Validation

- Built `IL2-SimpleRadioStandalone.sln` Release/x64 successfully.
- Ran `IL2-SR-CommonTests` Release/x64: 99/99 passed.

## IL2-SRS 1.0.4.7-beta.2 community update

### Added

- Added an Active Squad Ops summary at the top of the Combat Box Pilot Roster to highlight friendly squad groups operating on shared channels.
- Added a Help tab "What's New in this version" link that opens the GitHub release notes for the running build.

### Changed

- New server configurations now enable the second radio by default.
- The server now treats player name changes as roster-relevant updates so connected clients refresh roster data more reliably.

### Fixed

- Fixed stale connection-error state that could remain visible after a successful reconnect.
- Fixed the admin relaunch path so the original non-admin client exits before initializing audio/network state, reducing the chance of duplicate local SRS instances and port conflicts.

### Validation

- Built `IL2-SimpleRadioStandalone.sln` Release/x64 successfully.
- Ran `IL2-SR-CommonTests` Release/x64: 97/97 passed.

## IL2-SRS 1.0.4.7-beta.1 community update

### Added

- Added preliminary IL-2 Korea standalone support for client-side game detection, overlay focus, and telemetry setup.
- Added telemetry diagnostics in the Help tab for detecting third-party telemetry port conflicts, starting with IL2WinWing.

### Changed

- Improved the startup telemetry repair flow so users are warned when IL-2 is already running and the game must be restarted before repaired telemetry settings can take effect.
- Added Help tab guidance for radio overlays and exclusive fullscreen limitations.

### Notes

- IL-2 Korea support is intentionally beta quality. It has been verified to receive Korea telemetry once spawned, but broader multiplayer, server, auto-connect, intercom, and Steam-version testing is still needed.

## IL2-SRS 1.0.4.6 community update

### Added

- Added an active-radio indicator lamp to the radio overlay before the TX/RX lamps.
- Added separate key bindings for Radio 1 channel up/down and Radio 2 channel up/down.

### Changed

- Improved radio overlay inactive-state readability: inactive LEDs now show a dimmed version of their active colour instead of black.
- Dimmed inactive radio channel up/down controls and selected-channel indicators so inactive radios are easier to distinguish.
- Replaced the overlay player-count `PLTS:` label with compact `Σ` notation and widened the callsign/channel displays.
- Delayed RCI/RCO overlay callout messages briefly after an RCI comes on duty so they have time to settle in before pilots start calling.

### Fixed

- Fixed the favourite-server add button so new server configurations can be created reliably.
- Fixed standalone updater bootstrap behavior when launched from outside the install folder or when the installed client executable is missing.
- Improved release selection so a missing local client is treated as an unknown install instead of incorrectly reporting that no update is available.

### Validation

- Built `IL2-SimpleRadioStandalone.sln` Release/x64 successfully.
- Ran `IL2-SR-CommonTests` Release/x64: 93/93 passed.

## IL2-SRS 1.0.4.5 community update

### Added

- Added a Combat Box Pilot Roster window showing friendly callsigns, pilot names, tuned radio channels, and aircraft/vehicle when available from the roster JSON.
- Added Combat Box RCI/RCO status displays in the main client and radio overlay.
- Added full 12-channel radio controls directly in the overlay, including channel up/down controls and channel/intercom pilot counts.
- Added community-editable localization support for English, German, French, Spanish, Italian, and Russian.

### Changed

- Redesigned the client UI as a vintage 1940s communication set with themed equipment plates, readable status lamps, larger text, and analog VU meters.
- Reworked the radio overlay to follow the selected client theme and better handle speaker names, channel displays, sizing, and clipping.
- Improved selected-radio mute behavior so receive-only muting preserves transmit state and normal volume settings.
- Improved IL-2 `startup.cfg` telemetry setup and repair during install/client startup.
- Improved updater behavior, including beta release handling, direct updater download support, and more reliable release selection.

### Fixed

- Fixed joystick/PTT recovery after temporary USB disconnect/reconnect.
- Hardened microphone capture recovery to reduce cases where outgoing voice requires a restart.
- Cleaned up disconnect handling to reduce stuck transmit/receive state and lingering audio.
- Fixed IL-2 intercom routing for vehicle owners, commanders, and crew members.

### Validation

- Built `IL2-SimpleRadioStandalone.sln` Release/x64 successfully.
- Ran `IL2-SR-CommonTests` Release/x64: 84/84 passed.

## IL2-SRS 1.0.4.5-beta.10 community update

### Changed

- Redesigned the client UI as a vintage 1940s communication set: skeuomorphic equipment plates with bevelled edges, corner screws (randomised slots), and procedural grunge/scratches/chipped-paint weathering.
- Added two selectable themes - warm "Bakelite" (default) and cool "Grey" - chosen from Settings; the whole app and the radio overlay follow the selection.
- Replaced the bar VU meters with analog needle dials (dB scale, overload zone, glass cover).
- Indicator lamps now use bright-green "on" jewels; status lamps and coalition dots render as bezelled jewels.
- Increased UI text size ~20% for readability and switched headings/titles to a stencil face.
- Reorganised the General tab (Server and Overlays side by side; Microphone and Speakers panels moved here) and moved Audio Options into Settings.
- Gave the radio overlay the same equipment-plate treatment, themed to match the selected client theme.
- Themed the Connected Clients, Server Settings, and profile-name dialogs.

### Validation

- Built `IL2-SimpleRadioStandalone.sln` Release/x64 successfully.

## IL2-SRS 1.0.4.3 community update

### Changed

- Overlay speaker names now remain visible for 3 seconds after transmission ends, without a fade effect.
- Long speaker names now scroll in the overlay channel display instead of being truncated.
- Overlay channel displays now refresh immediately after changing channels.

### Fixed

- Fixed held speaker names overriding the current speaker display.
- Added diagnostics for slow DirectInput/PTT polling to help identify controller polling delays.
- Increased the PTT input watchdog timeout to reduce false-positive reconnect handling during slow controller polls.

### Validation

- Built `IL2-SimpleRadioStandalone.sln` Release/x64 successfully.
- Ran `IL2-SR-CommonTests`: 13/13 passed.

## IL2-SRS 1.0.4.2 community update

### Fixed

- Fixed joystick/controller hot reconnect so PTT and channel-select bindings recover after a temporary USB disconnect/reconnect.
- Fixed automatic input-device rediscovery failing from the background input thread due to WPF window-handle thread affinity.
- Added product GUID persistence for input bindings so recovered devices can be matched more reliably when Windows changes the DirectInput instance ID.

### Validation

- Built `IL2-SimpleRadioStandalone.sln` Release/x64 successfully.
- Ran `IL2-SR-CommonTests`: 12/12 passed.
- Confirmed by RufusK that joystick PTT reconnect now works after disconnect/reconnect.

## IL2-SRS 1.0.4.1 community update

### Fixed

- Fixed overlay pilot counter clipping when a channel or intercom has 10 or more pilots.

### Validation

- Built `IL2-SimpleRadioStandalone.sln` Release/x64 successfully.
- Ran `IL2-SR-CommonTests`: 12/12 passed.

## IL2-SRS 1.0.4.0 community update

### Fixed

- Fixed radio mute/unmute so muting a radio only lowers received audio for that radio and no longer affects microphone/transmit audio.
- Radio mute state is now tracked separately from the radio's actual volume, so normal volume settings are preserved while muted.

### Validation

- Built `IL2-SimpleRadioStandalone.sln` Release/x64 successfully.
- Ran `IL2-SR-CommonTests`: 12/12 passed.

## IL2-SRS 1.0.3.9 community update

### Added

- Added `Use Windows setting` to the client theme picker so SRS can follow the Windows light/dark app theme.
- Added localized labels for the new theme option in English, German, French, and Spanish.

### Changed

- New installs now default to `Use Windows setting`; if Windows theme detection is unavailable, the client falls back to light mode.
- When `Use Windows setting` is selected, the client updates its theme while running after Windows theme changes.

### Validation

- Built `IL2-SimpleRadioStandalone.sln` Release/x64 successfully.
- Ran `IL2-SR-CommonTests`: 12/12 passed.

## IL2-SRS 1.0.3.8 community update

### Changed

- RCI/RCO detection now accepts common callsign marker variations using `RCI_` prefixes or `_RCI` suffixes.
- Friendly RCI/RCO callsigns are displayed without marker underscores.

### Fixed

- Hardened client disconnect so UDP voice receive/decode is stopped before audio devices are torn down, reducing disconnect freezes and lingering audio.
- Cleared pending receive audio, transmit state, receive state, and PTT state during disconnect.
- Fixed overlay clipping when a Combat Box RCI/RCO callsign is shown below the RCI status bar.

### Validation

- Built `IL2-SimpleRadioStandalone.sln` Release/x64 successfully.
- Ran `IL2-SR-CommonTests`: 12/12 passed.

## IL2-SRS 1.0.3.7 community update

### Added

- Added Combat Box RCI status detection for clients whose player name ends with `__RCI`.
- Added Combat Box-only RCI status indicators to the radio overlay and main client window.
- Added input bindings to mute/unmute the opposite radio and mute/unmute both radios, using the existing selected-radio muted volume setting.

### Changed

- RCI indicators are only visible while connected to `srs.combatbox.net`.
- RCI status text now shows friendly-only, both-coalitions, opposition-only, inactive, and neutral/unknown states directly inside a color status bar.

### Validation

- Built `IL2-SimpleRadioStandalone.sln` Release/x64 successfully.
- Ran `IL2-SR-CommonTests`: 12/12 passed.

## IL2-SRS 1.0.3.6 community update

### Fixed

- Fixed radio and intercom overlay volume sliders so user value changes are applied immediately, including track clicks and other non-drag slider changes.
- Hardened microphone capture and encoding against bad audio states that could produce distorted outgoing voice until the client was restarted.
- Added recovery for unexpected microphone capture stops so the client attempts to restart capture without requiring a full app restart.

### Validation

- Built `IL2-SimpleRadioStandalone.sln` Release/x64 successfully.
- Ran `IL2-SR-CommonTests`: 12/12 passed.

## IL2-SRS 1.0.3.5 community update

### Added

- Added a one-time first-run prompt asking users whether they want to apply the community recommended profile settings to their current profile.
- Added localized prompt text for English, German, French, and Spanish.
- Added a PTT input watchdog that clears local transmit state if input polling stops updating, reducing the chance of a stuck hot mic after input-device failures.

### Changed

- The community recommended settings prompt now applies only after the user explicitly accepts it, and stores either the accepted or declined choice so the prompt is not shown again.
- The accepted settings are:
  - Radio switch works as PTT on.
  - Radio voice effect off.
  - Clipping effect off.
  - Text to speech on.
  - Selected radio muted volume set to `15%`.
  - PTT release delay set to `250 ms`.
  - Radio 1 audio channel set to `-0.75`.
  - Radio 2 audio channel set to `0.75`.

### Fixed

- Fixed local Release/x64 client builds so `IL2-SRS-AutoUpdater.exe` is copied into the client output folder.
- Fixed updater launch handling so the client resolves the updater executable path before launching it and falls back to the manual download page if launch fails.
- Fixed the PTT input polling loop so polling exceptions clear PTT state, request device rediscovery, and keep the polling thread alive.

### Validation

- Built `IL2-SimpleRadioStandalone.sln` Release/x64 successfully.
- Ran `IL2-SR-CommonTests`: 12/12 passed.

## IL2-SRS 1.0.3.4 community update

### Added

- Added a light/dark theme picker in the client settings, with light mode as the default.
- Added automatic radio overlay startup, controlled by a client setting.
- Added saved main-window and radio-overlay size/position restore on startup.
- Added mute/unmute audio cues for the selected-radio mute binding.

### Changed

- Changed selected-radio mute/unmute so it no longer announces through text-to-speech while muting.
- Changed default IL-2 radio startup channels so radio 1 starts on channel 1 and radio 2 starts on channel 2.

### Fixed

- Fixed radio overlay startup sizing so the larger default size is applied once and does not double on every restart.
- Fixed dark-mode readability for disabled buttons, hover states, favourites/server list headers and rows, generated grid cells, and themed button text.

### Validation

- Built `IL2-SimpleRadioStandalone.sln` Release/x64 successfully.
- Ran `IL2-SR-CommonTests`: 12/12 passed.

## IL2-SRS 1.0.3.3 community update

### Added

- Added twelve-channel support to the radio overlay, allowing all IL-2 radio channels to be selected from the overlay.
- Added compact two-row channel selector buttons for each radio in the overlay.

### Changed

- Refined the radio overlay layout to stay close to the original overlay footprint while supporting channels 1-12.
- Aligned radio status dots, intercom status dot, channel selector buttons, channel display boxes, volume sliders, and the opacity slider for a cleaner compact overlay.
- Preserved the fixed-aspect overlay resize behavior to reduce flicker while resizing.
- Clamped oversized saved overlay dimensions from previous test layouts back to the intended compact defaults.

### Fixed

- Fixed the overlay footer spacing so the opacity slider is no longer clipped.
- Fixed overlay status dot alignment between radio and intercom rows.
- Fixed black channel display box alignment against the selected radio status dot.
- Fixed IL-2 telemetry setup to allow SRS to reuse an existing telemetry device port when IL-2 already has a matching enabled endpoint.

### Validation

- Built `IL2-SimpleRadioStandalone.sln` Release/x64 successfully.
- Ran `IL2-SR-CommonTests`: 11/11 passed.

## IL2-SRS 1.0.3.2 community update

### Added

- Added client localization support for English, German, French, and Spanish.
- Added a language picker in the client settings.
- Added first-run OS language detection so new installs can start in the detected supported language.
- Added restart-to-apply behavior for language changes.
- Added external `.resx` translation files in `IL2-SR-Client/Localization/` so the community can improve machine-translated text without rebuilding the app.
- Added translation contribution documentation in `IL2-SR-Client/Localization/README.md`.
- Added automatic input-device rediscovery so joystick PTT bindings can recover after a temporary disconnect/reconnect without restarting SRS, when Windows exposes the same DirectInput device instance again.
- Added a bindable control to mute or unmute the currently selected radio while preserving the previous radio volume.
- Added a profile setting slider for the selected-radio muted volume, configurable from 5% to 50%.

### Changed

- Expanded the client localization pass across the main client tabs, settings, controls, favourites, help text, buttons, labels, headers, and related client windows.
- Updated localized UI layout so longer German, French, and Spanish text has more room.
- Enabled text wrapping for long control labels where needed.
- Aligned the controls page columns so device, button, assign, and clear controls stay visually consistent.
- Increased the main client window minimum size and allowed resizing to reduce clipping in translated layouts.
- Improved on/off toggle localization so toggles display the translated current state while preserving click behavior.
- Changed new profile defaults:
  - Radio voice effects off.
  - Radio clipping effects off.
  - PTT-as-switch on.
  - PTT release delay set to `250 ms`.
  - Radio 1 panned 50% left.
  - Radio 2 panned 50% right.
  - Radio RX start/end effects on.
  - Radio TX start/end effects on.
  - Text to Speech beta on.
- Updated packaged Release `default.cfg` to match the new defaults.
- Hardened installer `startup.cfg` telemetry setup:
  - Adds `[KEY = telemetrydevice]` when missing.
  - Enables telemetry when the section exists but is disabled.
  - Preserves existing third-party telemetry devices by adding the next free `addrN` SRS endpoint.
  - Handles read-only `startup.cfg` files and restores their original attributes.
  - Retries file access and verifies the final config contains the SRS telemetry endpoint.
- Replaced the old input-device restart error dialog with logging plus automatic rediscovery attempts, reducing interruption while flying.

### Fixed

- Fixed a startup crash caused by modifying a collection while it was being enumerated during localization.
- Fixed untranslated English text remaining visible after switching the client to German, French, or Spanish.
- Fixed translated text being clipped in the General, Controls, and Settings tabs.
- Fixed controls page rows and columns drifting out of alignment in Spanish and other longer translations.
- Fixed settings/profile toggles showing `OFF` even when enabled.
- Fixed settings/profile toggles not responding correctly after localization changed their displayed content.
- Fixed brittle installer telemetry insertion that relied on raw substring checks and could fail with existing telemetry sections.
- Fixed unsafe read-only handling in the installer that could overwrite file attributes incorrectly.
- Fixed stale DirectInput devices blocking joystick PTT after a temporary disconnect.
- Fixed IL-2 intercom routing so vehicle owners and crew members can hear each other using IL-2 parent vehicle/client IDs.
- Fixed manual update selection so clicking `No` opens the GitHub release page.
- Fixed auto updater release selection so it downloads the highest available release version instead of relying on GitHub API response order.

### Build Notes

- Rebuilt the Release client executable:
  - `IL2-SR-Client/bin/Release/IL2-SR-ClientRadio.exe`
- Rebuilt the Release installer executable after the telemetry fix:
  - `Installer/bin/Release/Installer.exe`
- Verified telemetry config handling with smoke tests for missing, disabled, existing third-party, idempotent, and read-only `startup.cfg` cases.
- Verified fresh profile defaults load with the updated profile settings.

### Investigated

- Reviewed feasibility for optional server-controlled voice proximity falloff/distance attenuation.
- Confirmed the routing/audio architecture can support proximity attenuation, but player position data is not currently present in `PlayerGameState`.
- Recommended implementation path:
  - Parse player position from IL-2 telemetry if available.
  - Add position fields to `PlayerGameState`.
  - Add server settings to enable proximity attenuation and configure falloff distances.
  - Apply attenuation client-side during voice receive, with optional server-side max-distance routing cutoff.
