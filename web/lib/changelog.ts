// Newest first. Each entry is what a user would notice, in plain words.
export const changelog: { version: string; date: string; title: string; items: string[] }[] = [
  {
    version: "0.9",
    date: "5 December 2026",
    title: "Your screen, your windows, your settings",
    items: [
      "Ask “what does this error say?” and Ruxip reads the window and explains it. Password-looking lines stay on your screen.",
      "About 130 settings from chat, now including touchpad gestures, what the lid and power button do, battery thresholds, dark mode for apps and Windows separately, Storage Sense and AutoPlay.",
      "Rotate the screen, choose the main screen and turn HDR on — each goes back by itself unless you keep it.",
      "Snap windows to halves and quarters, keep one on top, bring back a window stuck off-screen, minimise everything and bring it back.",
      "Music controls, notification settings per app, a solid background colour and the right graphics card per game.",
      "Zip and unzip, rename photos by the date they were taken, find big files, empty folders and broken shortcuts.",
      "Uninstall apps, install them with winget, see what's using the processor and which apps are online.",
    ],
  },
  {
    version: "0.8",
    date: "5 December 2026",
    title: "Schedules that run after you quit, and memory",
    items: [
      "Scheduled tasks still run when Ruxip is closed — Windows starts it quietly at the right time.",
      "Bring files back from the Recycle Bin.",
      "Ruxip remembers what you ask it to between chats, encrypted on your PC. See and delete notes in Settings → Memory.",
      "Voice mode: talk to Ruxip and hear the reply.",
    ],
  },
  {
    version: "0.7",
    date: "4 December 2026",
    title: "A new look",
    items: [
      "The new four-leaf logo, a Settings window inside the window, and plain line icons.",
      "Windows notifications for approvals, questions and finished tasks — each with its own switch.",
      "Recent actions with filters, and a Help panel with support tickets.",
    ],
  },
  {
    version: "0.6",
    date: "1 December 2026",
    title: "35 languages",
    items: ["The whole app in 35 languages, from Bengali and Hindi to Japanese and Swahili.", "Chat sections, archive, and keyboard shortcuts you can change."],
  },
  {
    version: "0.5",
    date: "30 November 2026",
    title: "Hello, Ruxip",
    items: ["New name and logo.", "Undo the last change from a button, and sleep, restart or shut down with approval.", "Task Manager, disk usage and approved PowerShell scripts."],
  },
  {
    version: "0.4",
    date: "26 November 2026",
    title: "Settings by their everyday names",
    items: ["Open any Settings page by asking for it.", "Battery, network, Bluetooth earbuds, screens, sleep timers, mouse and Game Mode from chat.", "Find files by describing them."],
  },
];
