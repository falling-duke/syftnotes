# Syft Notes' website

The public site: a home page with the downloads, the phone app guide, the privacy policy, the terms, a support page
and a comparison with Granola. It's plain HTML and CSS with some JavaScript that no page needs, and there's nothing to
build. It loads nothing from any other site: the privacy policy says so, and the check enforces it.

```
site/
  index.html          home: the room and what the app does in it, questions, downloads
  phone/index.html    Get the phone app: Tailscale, Add a phone, the QR code, the home screen, troubleshooting
  privacy/index.html  privacy policy, including Google's Limited Use disclosure
  terms/index.html    terms of use (MIT, as is)
  support/index.html  support: GitHub issues, private security reports
  granola-alternative/index.html  Syft Notes vs Granola and the other open-source ones: facts from their own pages, dated
  robots.txt, sitemap.xml  for search engines (below)
  404.html            the page for a missing address
  assets/
    site.css, site.js   the look, and the small script every page has
    scene.js, room.js   the home page's room: how it follows the scroll, and the 3D models
    three/              three.js 0.180.0, which draws the rooms (MIT, its licence beside it)
    fonts/, img/        the app's font and the wordmark's (Archivo), pictures of the app, the logo
    the icon, favicon, social picture, and the old films (on no page)
  check.mjs           the check CI runs before publishing (not published)
```

The look is the app's: its page colour, its ink pill buttons and its typeface (Atkinson Hyperlegible Next, served from
`assets/fonts/` under its Open Font License). The logo's four colours (coral, lilac, sky, mustard) mark which thing the
page is on. The site has one light look and no gradients. The logo is always the pixel s from `img/tile-light.svg` or
`img/icon.webp`.

**The home page is a room.** You're in the back row of a lecture with Syft Notes on your laptop, and the switch turns it
into a meeting. The page holds still while you scroll: you lean in to the laptop, then it shows the four things the app
does, one at a time, with a title and a line for each. The row of squares under the words goes straight to one.

To change the four things, edit the `<li>`s in `index.html`: the title, the line under it, `data-shots` (the pictures the
laptop shows, in turn) and `data-look` (the part of the picture a phone shows: its middle and its width, in hundredths).
Each one also has a picture and a description for when there's no 3D. Keep it to four: each one adds to how far people
scroll before the questions and the download. `room.js` builds both rooms out of plain shapes, so there are no 3D files
to load.

The 3D only starts after the rest of the page has loaded. The people in the room settle after a few seconds, and then
nothing is drawn until someone scrolls. Without 3D there's a still picture of the room, and the four things are a page of
pictures. That's what you get if you've asked your computer for less motion or your browser to save data, if the window
is very short, and if the browser has no JavaScript or can't draw 3D quickly. In `site.js`, taking the `moves` class off
the page is what switches to that.

**The pictures** are the real app, drawn off-screen by its own views from a made-up lecture and a made-up meeting, in the
shape of the laptop's screen (1600 × 1000). Draw them from the released version, so the site only shows what people can
download:

```sh
STUDYSTASH_SITE=$PWD/site/assets/img dotnet test engine/tests/StudyStash.Pictures --filter SiteShots
```

Files are cached for a day, so put the number after `?v=` up when a picture, `site.css` or a script changes.

The lecture is a made-up one on planetary gears. Its drawing is `engine/tests/StudyStash.Pictures/gears.svg`, with 54, 18
and 18 teeth, so the ratio of 4 in the notes, on the flashcard and on the room's board is the real one. If you change the
lecture, change all of them (`board()` in `room.js` draws the board).

The still pictures of the rooms (`img/room-class.webp`, `img/room-work.webp` and their `-phone` copies) are the first
frame of the scene, saved from its canvas: 2800 × 1000 with the laptop in the middle, or 780 × 912 for a phone with it
just left of the middle. Save them again if `room.js` or the first picture on the laptop changes.

The old films (`assets/study-stash-promo.mp4`, its poster `img/promo-poster.webp`, and the 50-second
`assets/study-stash-demo.mp4`) show the old name and logo, so they're on no page and the README no longer links to
them; they stay published until a new film replaces them.

## Preview

```sh
python3 -m http.server 8000 --directory site     # then open http://localhost:8000
node site/check.mjs                              # the same check CI runs
```

Every link is relative, so the site works at `https://syftnotes.com/`, at `https://study-stash-app.web.app/`, and under a
folder such as `<user>.github.io/study-stash/` alike. Only the link-preview tags (`og:url`, `og:image`) and each page's
`canonical` address name `https://syftnotes.com/`.
`check.mjs` fails if one starts with `/`. Pages are folders (`privacy/index.html`), so addresses are
`/privacy/`, `/phone/` and so on.

**The check** serves `site/` the way a static host does and fails when a page doesn't load or is missing `lang`, a
viewport, a `<title>`, a description or an `<h1>`; when its title, description, canonical address or line in the sitemap
is wrong; when an image has no `alt`; when any link, image, script or
stylesheet on the site doesn't resolve, or a `#fragment` names no id on its page; when a page loads anything from
another site; or when a download link isn't `Syft-Notes.dmg`, `SyftNotes-win-x64-Setup.exe`,
`SyftNotes-linux-x64.AppImage` or `SyftNotes-linux-arm64.AppImage` from `releases/latest/download/` (and the home
page must offer them all). It doesn't fetch outside links, so it passes
before a release with those assets exists.

## Being found

People look for "open source Granola alternative" or "AI note taker for lectures", so those words are in the pages'
titles, descriptions and first lines, where search engines and AI answers read them. Keep "free", "open source", "no bot
joins the call" and "on your own computer" near the top of the home page and `granola-alternative/`.

- **Adding a page:** give it its own title (70 characters at most) and description (160 at most), its `canonical` address,
  and a line in `sitemap.xml`. The check fails without them.
- **Changing what a page says:** change its `lastmod` in `sitemap.xml` to the day it's published. Google ignores the dates
  if they're often wrong, so leave it alone for a new stylesheet or a fixed typo.
- **Facts about other apps** go out of date. Check them again on their own pages every couple of months, and change the
  date at the bottom of the page.
- **Star ratings:** Google shows an app's price and stars only when it has real reviews. We have none, so there are none in
  the structured data. Don't make any up.

After publishing a new page, in [Google Search Console](https://search.google.com/search-console): **Sitemaps** →
`https://syftnotes.com/sitemap.xml` → **Submit** (once is enough), then paste the page's address in the bar at the top and
press **Request indexing**. [Bing Webmaster Tools](https://www.bing.com/webmasters) can copy the site over from there.

## Publishing

The site is hosted by **Firebase Hosting** in the `study-stash-app` Google Cloud project (the same project as the
Google Calendar sign-in), set up by `firebase.json` and `.firebaserc` at the repository's root: `site/` as it is,
without `check.mjs` and this README, with clean addresses (`/privacy/`). Its address is `https://syftnotes.com/`
once the domain is connected (below); it's also always at `https://study-stash-app.web.app/` (and
`study-stash-app.firebaseapp.com`).

By hand, from the repository's root, with the Firebase CLI signed in to an owner of the project:

```sh
node site/check.mjs && firebase deploy --only hosting
```

`.github/workflows/site.yml` runs the check on every pull request and every push to `main` that changes `site/**`.
It never publishes: publishing is only by hand, as above.

## The domain

The domain is **syftnotes.com**, bought on Cloudflare. To connect it:

1. Firebase console → **Hosting → Add custom domain**, type `syftnotes.com` (and `www.syftnotes.com`, redirecting to
   it).
2. In Cloudflare's DNS for the domain, add the `TXT` and `A` records Firebase shows, set to **DNS only** (the grey
   cloud, not proxied) so Firebase can see them and issue the HTTPS certificate itself (up to a day).

Nothing else changes: every link is relative, and the pages' link-preview tags already name `https://syftnotes.com/`.

## What Google and Microsoft need from this site

The calendar integration signs in to Google and Microsoft with OAuth. Both want a public homepage and privacy
policy on a domain the publisher controls.

| | Address (with the domain) |
|---|---|
| Homepage | `https://syftnotes.com/` |
| Privacy policy | `https://syftnotes.com/privacy/` |
| Terms of service | `https://syftnotes.com/terms/` |
| Support | `https://syftnotes.com/support/` |

### Google (OAuth consent screen, then verification)

In Google Cloud console, **Google Auth Platform → Branding**:

- **App name** Syft Notes, the **logo** (the repository's `assets/icon.png`, resized to 120 × 120), a **support email**.
- **Application home page**, **privacy policy link** and **terms of service link**: the three addresses above.
- **Authorised domains**: the domain. It must be verified as yours in
  [Google Search Console](https://search.google.com/search-console): add it as a **Domain** property, and Search
  Console gives a `TXT` record (`google-site-verification=…`) to add at the domain's DNS. Use the same Google
  account as the Cloud project (or add that account as an owner in Search Console).
- **Data access**: only the read-only calendar scope(s) the calendar code actually asks for (e.g.
  `https://www.googleapis.com/auth/calendar.readonly`, or the narrower `calendar.calendarlist.readonly` and
  `calendar.events.readonly`), plus `openid` and `email`. Calendar scopes are *sensitive*, so verification also asks
  for a justification and a short **demo video** showing the consent screen and where the app uses the data.

What reviewers check on the site, and where it is:

- The homepage says what the app does and links to the privacy policy (the footer, and the question about recordings).
- The homepage isn't just a sign-in page, and the app's name matches the consent screen: **Syft Notes**.
- The privacy policy says what Google data is used and why, where it's stored, that it's not shared, how to revoke
  it, and includes the **Limited Use** statement in the exact words Google asks for (`privacy/#google`).

### Microsoft (verified publisher)

- In Microsoft Entra admin center, **App registrations → the app → Branding & properties**: **Home page URL**,
  **Terms of service URL** and **Privacy statement URL**, the addresses above. The home page's domain should be the
  publisher domain.
- **Publisher domain**: verify the domain (**Branding & properties → Publisher domain → Verify**). Entra gives a
  JSON file to publish at `https://syftnotes.com/.well-known/microsoft-identity-association.json`. Put it at
  `site/.well-known/microsoft-identity-association.json`; Firebase Hosting publishes dot-folders (`firebase.json`
  ignores only the check and this README) and serves the file as it is. (Adding a DNS `TXT` record instead also works for a verified domain in
  the tenant.)
- **Verified publisher** then needs a Microsoft AI Cloud Partner Program (formerly MPN) account whose publisher
  domain matches, linked in **Branding & properties → Publisher verification**.

## Keeping it true

The privacy policy describes the code. When the app starts reading something new, contacting a new service, or
the calendar code changes its scopes or what it sends to the library, change `privacy/index.html` (and its "Last
updated" date) in the same pull request.
