# Turning on Firebase App Check

App Check makes Firebase refuse requests that don't come from the game's own
web page. Without it, a script can use the public Firebase config to create
thousands of guest accounts and saves, which on the free Spark plan could use
up the daily Firestore quota and stop saving for everyone until the next day.

The game is ready for it: `game/Web/bubba-firebase.js` turns App Check on as
soon as `APP_CHECK_SITE_KEY` has a value. While it is blank, nothing changes.

## Cost

App Check uses reCAPTCHA Enterprise, which is free for 10,000 checks a month
([Firebase docs](https://firebase.google.com/docs/app-check)). Each player
needs a check about once per token lifetime, so set the lifetime long (step 5)
to stay well inside that.

## Steps (about 15 minutes)

1. **Make a reCAPTCHA key.** Google Cloud console > Security > reCAPTCHA
   (Fraud Defense), project `bubba-street-fight-b7f9f` > Create key.
   Type: Web. Domains: the GitHub Pages address the game is served from,
   `bubba-street-fight-b7f9f.web.app` and `bubba-street-fight-b7f9f.firebaseapp.com`
   (the backup copy). Leave "Use checkbox challenge" off. Copy the key ID.
2. **Register the game in App Check.** Firebase console > Security >
   App Check > Apps > the web app > reCAPTCHA Enterprise, paste the key, Save.
3. **Put the key in the game.** Paste it into `APP_CHECK_SITE_KEY` in
   `game/Web/bubba-firebase.js`, rebuild the web game and publish it.
4. **Watch before enforcing.** In App Check > APIs, open Cloud Firestore and
   Authentication and look at the request chart for a day or two. Nearly all
   requests should be "Verified". Unverified ones are old cached copies of the
   game or scripts.
5. **Token lifetime.** In App Check > Apps, set the token time to live to
   24 hours to use fewer reCAPTCHA checks.
6. **Enforce.** Click Enforce on Cloud Firestore, then on Authentication
   (marked Preview). From then on, requests without a valid App Check token
   are refused.

If players report they can't save after step 6, click "Unenforce" on the
same page: it takes effect within minutes and nothing is lost.

## Also keep

- The budget alert and the billing kill switch (`firebase/functions/src/billingKillSwitch.ts`)
  if the project ever moves to the paid Blaze plan.
- Anonymous sign-in stays on: guests still play without an account.
