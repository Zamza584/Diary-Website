# Privacy Policy

**Last Updated: December 4, 2026**

## About this policy

Comfidiario is an independent personal journaling application developed and operated by an individual based in Lima, Peru. This policy describes information Comfidiario processes. It is written with reference to Peru's [Law No. 29733 on Personal Data Protection](https://www.gob.pe/institucion/anpd/normas-legales/2018427-29733-2011) and its current implementing regulation, [Supreme Decree No. 016-2024-JUS](https://www.gob.pe/institucion/anpd/normas-legales/6554453-16-2024-jus).

Privacy rights and duties vary by location and circumstances. This policy does not claim that Comfidiario complies with every privacy law in every jurisdiction. Nothing here limits rights that cannot be waived under applicable law.

## Information the app processes

- **Account information:** Name, email address, BCrypt password hash, account creation time, age-confirmation status and time, and whether and when you acknowledged the Privacy Policy and Terms of Service. The app also records whether and when you acknowledged the international-provider information in Profile. It does not record a version number for each policy acknowledgement.
- **Journal information:** Titles, selected cover themes, dates, page position and count, and the text and dates of entries associated with signed-in journals.
- **Unsigned journal information:** If you use the journal without signing in, its title, dates, page information, and entry text are saved in your browser's local storage on that device, not in the account database.
- **Suggestions:** The message and submission time. Suggestions are saved in the database without an account identifier.
- **Technical information:** The app uses request IP address information temporarily in memory to limit repeated login and suggestion attempts. The app does not add that address to the account or suggestion record. Hosting and infrastructure providers may process IP addresses, browser details, request times, and diagnostic logs under their own settings.
- **Optional services:** If Google sign-in is configured and you choose to use it, Comfidiario receives your name and email from Google. If you use browser dictation, your browser or its speech service may process microphone audio; Comfidiario receives the resulting transcript in the journal editor. If you email the operator, your email provider processes the message.
- **Support contributions:** The Support page links to PayPal. PayPal handles checkout; Comfidiario does not collect or store your card or bank details through the app.

The database schema retains fields for a former copyright-notice feature, including reporter contact and notice details. There is no current submission page for that feature. If you submitted a notice in the past, email the operator to ask whether a record remains.

## How information is used

Information is used to create and secure accounts, save and display journals, provide account export and deletion, receive suggestions, limit abusive requests, and respond to support or privacy requests. Journal content is not sold, used for targeted advertising, or used to train AI models. The app does not include its own analytics or advertising system.

You retain ownership and copyright in your journal content. The service and its infrastructure providers process it only as needed to provide, secure, and maintain Comfidiario, respond to your requests, or comply with law. The app does not provide a feature for publishing journals to other users.

## Storage and security

In production, the app redirects web traffic to HTTPS. Deployment instructions require an encrypted connection to the PostgreSQL database. For signed-in accounts, journal titles and entry text are protected with ASP.NET Core Data Protection before they are written to the database. Production deployment instructions store Data Protection keys in the database and protect them with a configured RSA certificate.

This is application-level encryption, not end-to-end encryption. The app must decrypt signed-in journal text to display it, so a person with authorized access to the application and its encryption keys could technically access it. The operator does not routinely read journal entries. Anonymous journal data in local storage is not encrypted by the app and may be accessible to someone using the same browser profile or device. These safeguards cannot guarantee security.

## About the Operator

Comfidiario is independently developed and operated by an individual based in Lima, Peru.

For privacy-related questions, requests, or concerns, contact:

**Email:** [comfidiario@gmail.com](mailto:comfidiario@gmail.com)

## Service providers and international transfers

The project's deployment documentation identifies Render for application hosting and Neon for PostgreSQL. Actual providers and regions depend on live deployment settings, which are not established in the application source. Data may be processed outside Peru; this policy does not claim a particular country or transfer safeguard.

The app also loads typefaces from Google Fonts and the GSAP animation library from jsDelivr. Google sign-in is optional and available only when configured. When your browser requests these services, they may receive ordinary request information such as your IP address, browser details, and requested page or resource. PayPal processes information directly when you follow its checkout link. Each provider has its own practices and privacy notices.

## Cookies, local storage, and tracking choices

Comfidiario uses functional authentication, session, and form-security cookies. An unsigned journal is saved in browser local storage. See the [Cookie Policy](/cookies) for cookie settings and instructions for clearing local storage.

The app does not include its own analytics or advertising trackers. It does not currently respond to browser “Do Not Track” signals, and it does not itself track users across third-party websites or include advertising networks. External providers may receive technical request information when your browser connects to them and may handle it under their own privacy and tracking practices.

## Retention and deletion

Signed-in account and journal records remain in the active database until you delete the account or journal, or the operator removes them. Deleting a journal removes it and its pages from the active database. Deleting your account removes the account and its associated journals and entries from the active database. Anonymous journal data remains in the browser until cleared; the app attempts to remove it when you sign in.

Suggestions have no automatic expiry or user-facing delete control. Email the operator to request deletion or correction of a suggestion or other information without a self-service control. The app does not set a fixed retention period for hosting logs or provider backups; their retention depends on the relevant operator and provider settings. No specific backup deletion deadline is promised.

## Your rights and privacy requests

Where Peru's Law No. 29733 applies, you may exercise rights provided by that law, including access, rectification, cancellation, and opposition (ARCO). Depending on the privacy laws applicable to you, you may also be able to request access, correction, or deletion, or exercise other rights. Eligibility and procedures vary.

To make a request, email [comfidiario@gmail.com](mailto:comfidiario@gmail.com). Include your account email, if relevant, the request you are making, and enough detail to identify the information involved. The operator may ask for proportionate information to verify your identity. Do not send your password or journal entries by email. You can also download available account and journal information through [Profile](/profile), or delete your account at [Delete account](/account/delete).

If Peru's law applies and you believe your rights have not been addressed, you may contact Peru's Autoridad Nacional de Protección de Datos Personales through its current procedures.

## Age restrictions

You must be at least 18 to create or use a Comfidiario account; parental or guardian consent does not create an exception. Account registration relies on your confirmation, and the app does not independently verify age. Unsigned journal mode is available without an account or age check. It is intended for adults; people under 18 must not use it. Because unsigned journal data stays in the browser, the operator cannot determine the user's age from that journal. Comfidiario is not directed to children under 13, and the operator does not knowingly solicit or collect personal information from them. If you believe a child has provided information to the operator, contact the operator.

## Changes to this policy

This policy may be updated when the service or its data practices change. The latest revision date appears above. Review this document periodically; material changes may also be presented through the service where appropriate.
