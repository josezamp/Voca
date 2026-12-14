import type { legalEs } from './legal.es';

export const legalEn: typeof legalEs = {
  label: 'Legal',
  home: 'Home',
  breadcrumb: 'Breadcrumb',
  contents: 'On this page',
  version: 'Version',
  updated: 'Last updated',
  published: 'Published',
  effective: 'Effective date',
  draft: 'Draft, not in effect',
  pending: 'Pending',
  operator: 'Data controller and operator',
  contact: 'Contact',
  unconfirmed:
    'The operator’s identity, address and contact channel must be confirmed before this document can be published.',
  authority: 'Rights and complaints with the AAIP',
  limitedUse: 'Chrome Web Store Limited Use requirements',
  privacy: {
    title: 'Privacy Policy',
    description:
      'Learn what data Voca uses to sync lyrics, what stays on your PC, how to disable Voca Cloud and LRCLIB and how to exercise your rights.',
    intro:
      'You can view lyrics without creating an account. Syncing happens on your PC. To find lyrics, Voca Desktop may contact Voca Cloud and LRCLIB.',
    sections: {
      scope: {
        title: 'Scope and controller',
        paragraphs: [
          'This policy covers Voca.Web, the Chrome and Edge extension, Voca Desktop for Windows and Voca Cloud services, including Voca Accounts and Voca Ratings. Voca’s operator in Argentina is responsible for the data processing described in this policy.',
          'Public registration remains closed. Accounts, ratings and reports are implemented, but actions that require a verified account are not yet available to the general public. The extension and Voca Desktop are installed separately.',
        ],
      },
      extension: {
        title: 'Player data',
        paragraphs: [
          'When installed, the extension shows a screen explaining what it reads and where it goes. Until you accept, it does not read the player or open Voca Desktop, and you can withdraw your acceptance from the extension options. The extension stores your choice, the date and the disclosure version in your browser. It starts reading only after it verifies that your consent was saved. If you withdraw your acceptance, the extension stops reading immediately, and if it cannot save that decision it tells you. Its scripts load only in the top-level page of each music.youtube.com tab, including background tabs. Once you accept, they read the video identifier, title, artist, duration, position, speed and playback state. If the identifier is missing, they may extract it from the player link.',
          'The extension keeps sessions in memory and prioritizes playing tabs. It sends data from one session at a time to Voca Desktop through Chrome Native Messaging, a local browser channel. This lets the app identify the song, find lyrics and follow pauses and seeks. Position, speed and playback state stay on the device.',
          'The extension makes no network requests of its own, sends no audio or full URLs and does not access other websites. It does not obtain Google passwords or tokens, read emails or private conversations, or record general browsing history.',
        ],
      },
      local: {
        title: 'Files on your PC',
        paragraphs: [
          'The %LOCALAPPDATA%\\Voca\\Lyrics\\youtube-music folder holds downloaded lyrics and copies of imported files (.lrc), timing offsets (.offset) and, for downloads, provider references, identifiers and content fingerprints or hashes (.json). File names can reveal the associated video.',
          'In %LOCALAPPDATA%\\Voca, appearance.json stores your theme, font, colors and other settings. The window.txt file stores window size, position and mode. If you sign in, account.bin holds your refresh token, username and display name, protected with DPAPI for your Windows user. The access token stays in memory. The privacy.json file records whether you turned Voca Cloud, automatic search and LRCLIB on or off, whether the installation predates that control, when you confirmed your choices and which version of the data-use information you saw when choosing. It is not sent to any service. If that information changes, or if Voca Desktop cannot verify which version you chose under, it stops contacting external services until you choose again.',
          'If you set VOCA_LYRICS_DIRECTORY, look for all these files in that folder. Under Privacy (Privacidad) in the Voca Desktop menu you can see how many lyrics and offsets are stored and delete downloaded lyrics, imported copies and offsets separately, or reset the appearance. Each deletion asks for confirmation and cannot be undone. To remove the rest, sign out, quit Voca and delete only the Voca files you choose. The imported original stays in its original location. Deleting local files does not delete your account or revoke a remote session by itself.',
        ],
      },
      cloud: {
        title: 'Voca Cloud',
        paragraphs: [
          'The shared catalog is optional and disabled until you choose. The first time you open Voca Desktop, a setup screen explains what is sent and lets you choose whether to turn on Voca Cloud, automatic search and LRCLIB. Until you save your choice, Desktop contacts none of those services, and closing that screen authorizes nothing. With all three off, Desktop works in local mode: it makes no requests on its own and uses only stored lyrics and files you import. Desktop only looks up missing lyrics automatically if you enable both automatic search and LRCLIB. If you enable LRCLIB and Voca Cloud, Desktop queries the catalog or identifies a version by sending the provider, video ID, title, artist and available duration to Voca.Api. It does not send local files, settings or offsets.',
          'These catalog lookups carry no session tokens and are not linked to your account, even when you are signed in. The connection can reveal your IP address. Data from the first lookup may remain in the catalog and be shown to others.',
          'The catalog stores identifiers, recording and lyrics metadata such as title, artist, album and duration, external references, versions, hashes, creation and provider lookup dates and a mismatch counter. It processes external lyrics to compute their hash and discards the text.',
          'To avoid repeated searches, the API caches results by title and artist in memory for 30 minutes by default. Catalog records are kept independently of accounts, with no confirmed deletion schedule.',
          'To disable it, open Privacy (Privacidad) in the Voca Desktop menu and turn Voca Cloud off. The change applies immediately, cancels lookups in progress and deletes nothing. While it is off, Desktop does not query the catalog or let you view ratings, rate or report. It does not sign you out or delete account.bin: the stored session is paused, and Desktop does not restore it, renew it or fetch your profile until you turn Voca Cloud back on. To end it, use Cerrar sesión. If you do so while Voca Cloud is off, Desktop warns you before sending the single request that invalidates the session on the server. Direct LRCLIB searches may continue while LRCLIB remains on. You can also restrict it for the whole machine by setting "Enabled": false under "VocaCloud" in appsettings.json next to Voca.exe, or VOCA_CLOUD=off before opening the browser, and restarting your browser and Voca.',
        ],
      },
      providers: {
        title: 'External services',
        paragraphs: [
          'Desktop and Voca.Api query LRCLIB by title and, when available, artist. Desktop may send variants or what you type in a search, and the lyrics ID to download a version selected manually or automatically. LRCLIB receives the requesting machine’s IP address, the client identifier and, if configured, the contact included in the user agent (VOCA_LRCLIB_CONTACT on Desktop). Under Privacy (Privacidad) you can turn off automatic search, so Desktop searches only when you choose Buscar letra, or turn off LRCLIB. With LRCLIB off, Desktop sends it no searches or downloads and does not query the Voca Cloud catalog either, because that lookup makes Voca.Api search LRCLIB. Stored lyrics and files you import keep working.',
          'Cloudflare helps deliver and protect the website and API. It may process IP addresses, requested URLs and headers. The public website also uses its performance measurement service, described below. If you follow links to the repository or downloads, GitHub receives your request.',
          'YouTube Music handles playback and your Google account under its own terms. Voca is independent of Google, YouTube and LRCLIB. External services may process data outside Argentina. Destinations, safeguards and applicable retention periods still need confirmation.',
          'No production email provider has been confirmed. Once delivery is enabled, the provider will receive your email address, username and the message containing the relevant security notice, verification link or recovery link.',
        ],
      },
      accounts: {
        title: 'Accounts and security',
        paragraphs: [
          'An account is optional. Creating one requires a username, email address and password. For active accounts with a verified email address, the internal identifier, username and optional display name are public.',
          'Your email address and its verification status, password hash, account status, roles, creation and modification dates, failed attempts, lockouts, session data, authorizations and tokens are private. When you register, your account records the version of the terms you accepted and the date of acceptance. If the version changes or the record is incomplete, we ask you to review and accept the terms before signing in again. The new acceptance replaces the previous one. You can cancel and keep using Voca without an account. Contractual acceptance does not replace specific consent.',
          'In the Desktop flow you enter your password in the browser on Voca.Api pages. ASP.NET Core Identity manages the hash. Sign-in uses HTTPS and OpenID Connect with PKCE, with a local callback to the app. The extension receives no credentials or tokens. With Voca Cloud on, Desktop may renew your session on startup; while it is off, it neither restores nor renews it. It sends tokens only to Voca.Api. These measures reduce risk, but no system is infallible.',
        ],
      },
      ratings: {
        title: 'Ratings and reports',
        paragraphs: [
          'Playing a song never casts a vote or files a report. The average, vote count and distribution are public. Your session is used to view, change or remove your vote, report an issue or request a catalog refresh. These actions identify the recording or the relevant association and version.',
          'When you rate lyrics, Desktop sends one to five stars and the hash to verify the version. The API stores the vote, its dates and its private link to your account until you withdraw the vote or delete the account. You can change it in the rating window.',
          'Reports store the author, category, optional text, status, date and references. Only authorized moderators and administrators can view them through the API. Avoid including sensitive information. When a moderator verifies an association, the service records who did so and when. Verification is shown publicly.',
          'Deleting the account removes your votes from calculations and erases the author and text of your reports. The category, references, status and date remain. Your verifications remain without identifying you as the moderator. There is no confirmed deletion schedule for these remaining records.',
        ],
      },
      retention: {
        title: 'Logs and retention',
        paragraphs: [
          'Voca.Api limits its logs to operational notices, types of failures and counts of discarded results. When an internal error occurs, it generates a random code to help locate that error without logging your account or the song. To limit requests it uses the IP address or an IPv6 prefix in memory in one-minute windows. Certain operations use per-account limits over a minute or an hour. These windows do not determine log retention.',
          'Authentication uses failed attempts, lockouts, dates and session states to protect your account. By default, access lasts 15 minutes and sessions allow up to 30 days of inactivity and 90 days in total. A daily task requests cleanup of eligible tokens and authorizations with a configurable 14-day threshold. Expiration does not guarantee immediate deletion.',
          'Account data is kept while the account exists. An expired unconfirmed registration may be removed on a new registration attempt. Account deletion revokes sessions. The IIS server, Cloudflare and other diagnostic systems may separately record your IP address, the requested URL and other connection data. We still need to confirm which logs are kept in production, who can access them, how long they are retained and when backups are deleted.',
        ],
      },
      web: {
        title: 'Cookies and analytics',
        paragraphs: [
          'Voca.Web stores the language in localStorage under voca.locale. You can clear site data in your browser. If you block storage, you can still read and switch languages during the visit. Voca.Web code does not use sessionStorage or set third-party cookies.',
          'On the public website, Cloudflare Web Analytics receives performance data such as the visited URL, a page load identifier, navigation and rendering times and technical browser data. This web measurement is independent of the extension. Infrastructure cookie settings and consent requirements in each territory still need review.',
          'Voca.Api pages use the temporary voca.signin cookie to complete sign-in and voca.af to protect forms against forged requests. The first cookie is removed when the authorization code is issued. You can clear API site cookies in your browser. These legal pages require neither sign-in nor acceptance of optional cookies.',
        ],
      },
      rights: {
        title: 'Your rights and deletion',
        paragraphs: [
          'Under applicable law, including Argentina’s Law 25,326, you can request access, correction, updating or deletion of your data and withdraw consent where it is the basis for processing. You may have additional rights in your country.',
          'Under My account (Mi cuenta) you can review your profile and change your display name. To delete your account, choose Eliminar cuenta. In your browser enter your username or email and your password, check the confirmation box and submit the form. This is irreversible and leaves files on your PC untouched.',
          'For other requests, tell the controller which right you want to exercise and which data is involved. Identity verification may be necessary. Never send passwords or tokens. In Argentina you can file a complaint with the Agency for Access to Public Information (AAIP).',
        ],
      },
      'limited-use': {
        title: 'Chrome Limited Use',
        paragraphs: [
          'Voca will use information obtained through the extension in compliance with the Chrome Web Store User Data Policy, including its Limited Use requirements. This applies to derived and aggregated data as well.',
          'The sole purpose is to provide and improve synchronized lyrics display, including lyrics lookup. Transfers and human access are restricted to the circumstances permitted by that policy. Voca does not sell personal data or use it for personalized advertising, lending or creditworthiness assessments.',
          'This policy does not replace the prominent disclosure and informed consent required by the Chrome Web Store before installation. Once installed, the extension also asks for consent before reading the player.',
        ],
      },
      contact: {
        title: 'Changes and contact',
        paragraphs: [
          'We will publish changes on this page with the version and dates. If uses or recipients change materially, we will provide prominent notice before applying the change and seek consent where required. For privacy questions and requests, use the controller’s contact channel.',
        ],
      },
    },
  },
  terms: {
    title: 'Terms of Service',
    description:
      'Terms for using Voca, its synchronized lyrics, optional accounts, shared catalog and user contributions.',
    intro:
      'Voca lets you follow the lyrics as a song plays. These terms explain how you can use the software, what you can share and which rights you keep.',
    sections: {
      scope: {
        title: 'Acceptance and scope',
        paragraphs: [
          'These terms govern the use of Voca.Web, Voca Desktop, the Chrome and Edge extension and Voca Cloud services, including Voca Accounts and Voca Ratings. Voca’s operator is based in Argentina.',
          'Read the current terms before using Voca. If you disagree, do not use the service. When registration opens, you will need to accept the terms to create an account. The Privacy Policy explains data processing. Accepting the contract does not mean consenting to specific uses of data.',
        ],
      },
      service: {
        title: 'What Voca offers',
        paragraphs: [
          'The extension connects YouTube Music to a Windows overlay. You can find and view synchronized lyrics, import LRC files, adjust timing and customize their appearance. Desktop saves lyrics and preferences on your PC. The website demo simulates playback without audio.',
          'The shared Voca Cloud catalog is optional and disabled until you turn it on. You can turn it on or off as explained in the Privacy Policy. Basic features do not require an account. Public registration remains closed. Personal ratings and reports require a verified account and are not yet available to everyone.',
        ],
      },
      license: {
        title: 'License to use Voca',
        paragraphs: [
          'The operator grants you a limited, non-exclusive, free license to install and use the copies of Voca it distributes and to access its services under these terms. You retain the rights granted by law and the specific licenses that apply to each component.',
          'Access to the code alone does not grant permission to redistribute it. Third-party components retain their own licenses. This permission does not transfer trademarks, songs or lyrics.',
        ],
      },
      accounts: {
        title: 'Accounts and security',
        paragraphs: [
          'If you create an account, provide accurate information, your own email address and a username you can keep. Verify your email and keep your information current. Protect your password and sessions. Use only accounts you are authorized to use.',
          'If you suspect unauthorized access, change your password, close your sessions and notify the operator. Never include passwords or tokens in a report.',
        ],
      },
      conduct: {
        title: 'Acceptable use',
        paragraphs: [
          'Do not send spam or malicious content, impersonate others, harass anyone or publish other people’s data without permission. Respect copyright, trademarks and other third-party rights.',
          'Do not manipulate votes or reports, abuse the API, bypass request limits, attempt unauthorized access to accounts or systems, attack infrastructure or interfere with the service.',
        ],
      },
      copyright: {
        title: 'Lyrics and copyright',
        paragraphs: [
          'Songs and lyrics belong to their respective rights holders. Voca does not acquire ownership or grant licenses to third-party content. Availability on LRCLIB does not imply permission to publish, copy or redistribute lyrics.',
          'Desktop obtains external lyrics from LRCLIB. An LRC file you import is copied locally. Use content you have permission to use or that the law allows you to use. The Voca Cloud catalog stores references, metadata and hashes without retaining or redistributing the text of external lyrics.',
          'If you believe intellectual property rights are being infringed, write to the operator’s contact address. Identify the work, the disputed reference or URL, your relationship to the rights holder and a way to respond. Avoid reproducing the complete lyrics.',
        ],
      },
      contributions: {
        title: 'Contributions and moderation',
        paragraphs: [
          'Usernames and display names are public on active verified accounts. Voluntary ratings contribute to the public average, count and distribution. Reports are intended for authorized moderators. Submit relevant information in good faith.',
          'You keep your rights to your contributions and allow Voca to process and display them as described for these features and in the Privacy Policy. The operator may review, restrict or remove abusive or unlawful content proportionately. A report does not automatically hide lyrics.',
          'Voca does not yet support publishing community lyrics. Specific terms for permissions, attribution, moderation and removal will be defined before enabling this feature. These terms grant no license to future lyrics.',
        ],
      },
      providers: {
        title: 'Third-party services',
        paragraphs: [
          'Voca is independent of Google, YouTube and LRCLIB. It is not an official product and has no endorsement from them. Their own terms apply when you use their services. Changes to YouTube Music, LRCLIB or their interfaces may affect syncing, searches and downloads.',
        ],
      },
      availability: {
        title: 'Availability and updates',
        paragraphs: [
          'Maintenance, updates and changes to browsers, Windows or external services may cause interruptions or require a compatible version. The operator may adjust features to maintain the service and will communicate important changes.',
          'Continuous availability and lyrics for every song are not guaranteed. Versions, timing and recommendations may contain errors. Keep backups of local files you wish to preserve.',
        ],
      },
      pricing: {
        title: 'Free access',
        paragraphs: [
          'Voca is currently free. Optional paid features may be offered in the future. Their scope, price and conditions will be disclosed before purchase and will require your agreement. These terms do not authorize charges or automatic subscriptions.',
        ],
      },
      closure: {
        title: 'Suspension and deletion',
        paragraphs: [
          'For abuse, unauthorized access or serious or repeated breaches, the operator may restrict access, suspend the account or, if necessary and proportionate, delete it. You can request review through the contact channel. These measures will respect legally required notices and rights.',
          'You can delete your account under Mi cuenta → Eliminar cuenta. Enter your username or email and your password and confirm deletion in the browser. Sessions are revoked and your profile and votes are deleted. Reports retain operational data without the author or text. Verifications remain without the author. The catalog and files on your PC remain.',
        ],
      },
      liability: {
        title: 'Liability and law',
        paragraphs: [
          'Each party is responsible for damages attributable to it under applicable law. To the extent permitted by law, the operator is not liable for failures solely attributable to factors beyond its reasonable control. Nothing here excludes mandatory legal liability or limits non-waivable consumer rights.',
          'Argentine law applies where appropriate, without displacing mandatory protections or the jurisdiction of competent courts recognized under the laws of your jurisdiction.',
        ],
      },
      contact: {
        title: 'Changes and contact',
        paragraphs: [
          'We will publish each update at this address with its version and dates. We will give notice of material changes before they take effect and request renewed acceptance when required. For questions, review requests or intellectual property claims, contact the operator.',
        ],
      },
    },
  },
};
