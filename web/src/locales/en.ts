import type { Dictionary } from './es';
import { legalEn } from './legal.en';

export const en: Dictionary = {
  legal: legalEn,
  meta: {
    title: 'Voca · Synced lyrics for your music',
    description:
      'Voca shows synced lyrics in a floating Windows window while your music plays in YouTube Music. Every word. Every beat.',
  },
  slogan: 'Every word. Every beat.',
  common: {
    comingSoon: 'Coming soon',
    skipToContent: 'Skip to content',
    opensInNewTab: 'opens in a new tab',
  },
  nav: {
    label: 'Main navigation',
    features: 'Features',
    customization: 'Customization',
    community: 'Community',
    download: 'Download',
    home: 'Voca, go to home',
    openMenu: 'Open menu',
    closeMenu: 'Close menu',
    language: 'Language',
    languages: { es: 'Español', en: 'English' },
  },
  hero: {
    eyebrow: 'Your music, every word.',
    title: 'Feel every lyric.',
    description:
      'Enjoy your favorite songs with lyrics synced in real time. A music experience that adapts to you, whatever you happen to be doing.',
    primaryCta: 'Download Voca',
    secondaryCta: 'See how it works',
    facts: 'For Windows · Works with YouTube Music in Chrome and Edge',
    previewHint: 'This is a demo: try pausing, seeking or switching the theme.',
  },
  preview: {
    label: 'Interactive Voca demo',
    demoTag: 'Demo',
    simulated: 'Simulated playback, no audio',
    play: 'Play',
    pause: 'Pause',
    restart: 'Restart the demo',
    seek: 'Song position',
    minimalOn: 'Show lyrics only',
    minimalOff: 'Show the window controls',
    earlier: 'Move the lyrics half a second earlier',
    later: 'Move the lyrics half a second later',
    delay: 'Lyrics offset',
    statusPlaying: 'Playing',
    statusPaused: 'Paused',
    findLyrics: 'Find lyrics',
    linkLrc: 'Link .lrc',
    lyrics: 'Lyrics of the demo song',
    theme: 'Demo theme',
    fictional: 'Fictional song and artist, written for this demo.',
  },
  themes: {
    classic: { name: 'Classic', description: 'The default look of Voca.' },
    midnight: {
      name: 'Midnight',
      description: 'Near-black background and white lines, for late hours.',
    },
    lavender: {
      name: 'Lavender',
      description: 'Dark violet background, with the active line in lilac.',
    },
    ocean: {
      name: 'Ocean',
      description: 'Deep blue background, with the active line in sky blue.',
    },
    karaoke: { name: 'Karaoke', description: 'Centered, large, bold lines in yellow.' },
    floating: {
      name: 'Floating',
      description: 'No background: the lines float over your desktop.',
    },
  },
  features: {
    title: 'Made to keep the music company',
    intro: 'Everything here already works in Voca.',
    synced: {
      title: 'Synced lyrics',
      body: 'The line being sung stays up front, the next one is ready, and the rest scrolls like a teleprompter. Pause the song and the lyrics wait with you.',
      sample: [
        'better than any goodbye',
        'Every word arrives on time',
        'every silence finds its place',
        'If the night comes asking for you',
      ],
    },
    floating: {
      title: 'Floating window',
      body: 'Always on top of whatever you are doing. Move it, resize it from any edge, and Voca remembers where you left it.',
    },
    search: {
      title: 'LRCLIB search',
      body: 'When the match is clear, Voca picks the lyrics for you. Otherwise, compare versions by album and length and keep the right one.',
      useThis: 'Use these lyrics',
      versions: [
        { album: 'Lit Windows', length: '3:42', match: true },
        { album: 'Live at the Harbor', length: '4:05', match: false },
        { album: 'Winter Sessions', length: '3:39', match: false },
      ],
      matchLabel: 'Match',
    },
    sync: {
      title: 'Sync adjustment',
      body: 'Nudge the timing half a second at a time. The offset is saved for each song.',
    },
    minimal: {
      title: 'Lyrics-only mode',
      body: 'Hide the panel and keep the current and next lines over a transparent background.',
      sample: ['Let it play, let it play again', 'let the lyrics find me awake'],
    },
    lrc: {
      title: 'Your .lrc files',
      body: 'Link a file of your own to any song. Voca keeps a copy on your PC and never publishes it.',
    },
    player: {
      title: 'YouTube Music',
      body: 'An extension for Chrome and Edge reads the player. The audio keeps coming from your browser.',
    },
    themes: {
      title: 'Visual themes',
      body: 'Voca ships with six themes and lets you adjust the font, size, colors and background transparency.',
      link: 'See the themes',
    },
  },
  how: {
    title: 'How it works',
    steps: [
      {
        title: 'Install Voca',
        body: 'Set up the desktop app, register it for your Windows user and load the extension in Chrome or Edge.',
      },
      {
        title: 'Play your music',
        body: 'Open YouTube Music in the browser and start a song. The Voca window shows up on its own.',
      },
      {
        title: 'Enjoy the lyrics',
        body: 'Voca finds the lyrics on LRCLIB and follows them line by line. If there are several versions, you choose.',
      },
    ],
    more: 'See the installation steps',
  },
  customization: {
    title: 'A window in your style',
    body: 'Pick a theme and watch the background, the line colors, the size and the alignment change.',
    note: 'These are the six Voca themes, with the colors, size and alignment they have in the app. You will find them under the Appearance menu, where you can also change the font and adjust every value.',
    pickerLabel: 'Themes available in the demo',
  },
  community: {
    title: 'Music connects us. So do lyrics.',
    body: 'Let’s build a community where every song can have its best synced version.',
    listLabel: 'What you will be able to do',
    items: [
      { title: 'Create an account', body: 'Optional: Voca works the same without signing in.' },
      {
        title: 'Share authorized lyrics',
        body: 'Your own, public domain, or shared with permission.',
      },
      { title: 'Create LRC files', body: 'An editor to sync lyrics line by line.' },
      { title: 'Fix timings', body: 'Improve the sync of a song together.' },
      { title: 'Rate versions', body: 'So the best sync is easy to find.' },
      { title: 'Recognize contributions', body: 'Give credit to the people who contribute.' },
    ],
    status:
      'The first two steps are done: Voca Cloud, an optional shared catalog of references to lyrics, and accounts, which are already part of the app although sign-up is not open yet. Sharing, fixing and rating lyrics come later.',
    roadmap: 'See the roadmap',
  },
  download: {
    title: 'Downloads',
    statusTitle: 'There is no public installer yet',
    statusBody:
      'Voca is in development. Today it is installed from source, following the steps below. When an installer exists, it will be here.',
    sourceCta: 'View the code on GitHub',
    downloadCta: 'Download Voca',
    version: 'Version',
    versionNote: 'in development',
    platform: 'Platform',
    requirementsTitle: 'Requirements',
    requirements: {
      runtime: 'to run Voca',
      browsers: 'with YouTube Music',
      build: 'only to build from source',
      browserJoin: ' or ',
      minVersion: 'or later',
    },
    installTitle: 'Installation',
    steps: [
      'Download the package, extract it to its permanent location and open PowerShell in that folder.',
      'Run {register} to register Voca for your Windows user.',
      'In chrome://extensions or edge://extensions turn on Developer mode, choose Load unpacked and select the {extension} folder.',
      'Open or reload YouTube Music and play a song.',
    ],
    installNote:
      'Keep the folder in its final location: the browser stores the path to the executable.',
    extensionTitle: 'Browser extension',
    extensionBody:
      'The extension for Chrome and Edge is not published in the stores yet. For now it is loaded by hand, in developer mode.',
    installer: {
      cta: 'Download the installer',
      size: 'Size',
      sha256: 'SHA-256',
      sha256Note: 'Compare this value with the downloaded file (Get-FileHash in PowerShell).',
      runtimeIncluded: 'included in the installer',
      noAdmin: 'Installs for your user, without administrator rights.',
      compatibility: 'Compatibility',
      compatibilityBody:
        'Chrome with the extension from the Chrome Web Store. Edge can install the same extension if you allow extensions from other stores.',
      zip: 'ZIP package (advanced)',
      zipNote: 'For manual installs with PowerShell, following the README.',
      instructions: 'Full instructions',
      steps: [
        'Download Voca Desktop.',
        'Run the installer and follow the wizard. It registers Voca in Chrome and Edge, without PowerShell.',
        'Add the Voca extension from the Chrome Web Store.',
        'The extension explains what it reads from the player: accept or decline its disclosure.',
        'The first time it opens, Voca Desktop asks which external services it may query.',
        'Open YouTube Music and play a song.',
      ],
    },
  },
  footer: {
    navLabel: 'Secondary navigation',
    product: 'Product',
    project: 'Project',
    repository: 'Repository on GitHub',
    roadmap: 'Roadmap',
    docsSoon: 'Documentation',
    independence:
      'Voca is an independent project. It is not affiliated with or endorsed by YouTube Music, Google or LRCLIB. Trademarks belong to their owners.',
  },
  notFound: {
    title: 'This page does not exist',
    body: 'The link may be mistyped, or the section may not be published yet.',
    back: 'Back to home',
  },
};
