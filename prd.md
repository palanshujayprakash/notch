Build a Windows desktop notch app inspired by the feature categories of Vayli. I want comparable functionality, but this app must be free: no subscription, trial, paid tier, license key, in-app purchase, ads, or paywall. Create an original interface and implementation; don’t copy Vayli’s branding, assets, or source code.

BEFORE BUILDING
1. Inspect the current workspace and identify the app framework and existing code.
2. Check which skills are available in Antigravity for this workspace.
3. Activate and follow the relevant installed skills before doing the work:
   - Superpowers brainstorming and writing-plans for requirements and implementation planning.
   - Ponytail for keeping the design and implementation minimal.
   - GSD Core skills for project setup, planning, execution, and verification, if available.
   - CodeRabbit review skills for a final code review, if available.
4. Tell me which skills you found and will use. If a requested skill is missing, say so and use the closest available skill.
5. Make a short plan, then continue into implementation. Don’t stop after presenting the plan or ask me to approve ordinary implementation choices.

PRODUCT
Create a compact, modern notch panel attached to the top edge of the screen. It should expand to show optional tools and modules. Let users enable or disable modules and keep the panel uncluttered.

FEATURES TO IMPLEMENT
1. Home dashboard: quick view of system status, weather, focus timer, recent clipboard item, notes, and currently playing media.
2. Clipboard history: searchable copied text, links, and images; allow pinning reusable items. Avoid collecting passwords or sensitive clipboard contents where practical.
3. Notes: quick notes and checklists that save automatically.
4. Links and search: saved shortcuts plus web search.
5. Weather: current weather and forecast, with Celsius/Fahrenheit setting.
6. Unit converter: common length, weight, temperature, data, volume, speed, time, and currency conversions. Clearly disclose if currency rates need an internet source.
7. File tools:
   - A file shelf to temporarily park and retrieve local files.
   - Image conversion/resizing on the PC.
   - Optional local-network phone-to-PC file transfer. Keep it off until the user enables it; explain network/PIN behavior and don’t upload files to a cloud service.
8. Timers and focus: countdown, stopwatch, Pomodoro, breaks, and optional reminders.
9. Calendar: local events and reminders; calendar subscriptions may be optional.
10. Clock: local time plus selectable world clocks.
11. Screen time: per-app usage totals and optional limits, with clear local data storage.
12. System status: CPU, memory, disk, Wi-Fi, battery, and volume when available.
13. Message banner: show a short custom status message on the notch.
14. AI coding usage: optionally read locally stored usage data from supported coding tools. Don’t request API keys or send usage logs elsewhere.
15. Website analytics and revenue: offer optional connectors for services like Plausible/DataFast and Stripe/Gumroad. Do not connect accounts, transmit data, or make network requests until the user explicitly configures and enables a connector.
16. Music controls: show currently playing track and artwork when available, with playback controls.
17. Optional visual extras such as edge lighting or a small companion animation. Make them easy to turn off.

FREE AND PRIVACY REQUIREMENTS
- Every feature included in this app must remain available without payment.
- No subscription, trial, premium tier, license key, in-app purchase, ads, or paywall.
- Prefer local processing and local storage. Explain clearly whenever a feature needs internet access or a third-party service.
- Don’t add analytics or telemetry that sends usage data away from the PC.
- Ask before connecting a third-party account or sending user data to a service.
- Keep secrets and tokens out of source code and logs.
- Make optional network integrations disabled by default.

WINDOWS AND IMPLEMENTATION
- Target Windows 7 through Windows 11 where practical. Verify actual runtime and API compatibility before claiming support; explain which features need newer Windows versions.
- Inspect the existing workspace before choosing the stack. Prefer a lightweight approach, but prioritize a reliable, maintainable Windows app.
- Support different display sizes, scaling, multiple monitors where practical, and common dark/light themes.
- Make the notch stay above windows when configured, provide a clear way to open/close it, and allow users to choose which modules appear.
- Implement features in sensible phases. First make the notch shell and core running-window/system dashboard work; then add modules in small, verifiable increments. Keep the project runnable throughout.

QUALITY
- Handle unavailable hardware and services gracefully, such as no battery on a desktop.
- Add useful errors and empty states, and don’t show fake values as real data.
- Run the available build and verification checks, then fix issues found.
- Use the CodeRabbit review skill if present; otherwise inspect the changed files for obvious defects.
- At completion, summarize implemented features, how to run the app, verified Windows support, remaining limitations, and checks performed.