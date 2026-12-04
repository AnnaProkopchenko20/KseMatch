# Explicit Slack app and web handoff

The previous contact button submitted an authenticated form and redirected straight to the workspace's HTTPS member-profile URL. That is Slack's documented profile-link format, but it is not an explicit native app command. Slack may show its own browser/login/launch page, depending on the user's browser session and settings. The reported production failure has not been reproduced against the user's signed-in Slack client; a wrong workspace URL or member ID remains another possible cause to check.

The new flow keeps the validated contact POST and its usage/PostHog event, then redirects to a same-origin handoff page. That page offers ordinary links:

- **Open in Slack app:** `slack://user?team=WORKSPACE_ID&id=MEMBER_ID`. This opens a conversation with the selected member in the selected workspace; it does not promise a profile card or send a message.
- **Open Slack profile on web:** the documented workspace profile URL. This remains available without native configuration and when Slack is not installed or protocol launch is denied.

Native launch is a deliberate click, not an automatic timer or POST redirect. It does not depend on JavaScript or require expanding the form-action policy to allow arbitrary protocols/hosts. Browser/OS permission to launch Slack and membership/sign-in to the workspace are still required.

## Configuration

Keep the existing `EventFlow__SlackWorkspaceUrl` as the actual HTTPS workspace origin. Add **`EventFlow__SlackWorkspaceId`** with the real ID beginning with T. It is a workspace identifier, not an API token; no Slack app registration, OAuth permissions or API integration is required. A blank ID leaves the web fallback available. A malformed ID is rejected by startup validation.

To find the ID: in the signed-in desktop app, click the workspace name and locate its workspace URL. Open that exact URL in a browser, sign in there if needed, and load the browser client. Its address contains `/client/T.../`; copy the actual T-prefixed ID. Example IDs in source/docs are placeholders, not KSE's identifier.

No database migration is required. Deploy the code/configuration together after review. The current production app has not been changed by these local edits.

## Measurement and access

The existing POST still validates the signed-in actor, event availability, published creator/contact and eligible recipient before recording one `contact_attempt`. GET requests and reloading the handoff page do not record additional attempts. This metric records requesting the contact handoff, not proof that Slack opened or that a message was sent. Native/web fallback clicks are not separate events. Handoff URLs are revalidated on every GET and stop serving contact details when the target withdraws/hides their profile or the event finishes/cancels.

## References

- https://slack.com/help/articles/360003827751-Create-a-link-to-a-members-profile-
- https://docs.slack.dev/interactivity/deep-linking/
- https://slack.com/help/articles/221769328-Locate-your-Slack-URL-or-ID

## Manual check after deployment

Local validation: 192 automated tests passed; the disposable real-PostgreSQL test was skipped. Release publish passed. Headless Edge verified the same-origin POST handoff, explicit app/web URLs, reload, updated posting label and layout at 320, 390, 768 and 1440 px. Native OS launch was not invoked with test IDs; the real workspace/client check below is still required.

With two KSE accounts, check the recipient's member ID and the configured workspace ID, then click a contact button. On the handoff page, choose Open in Slack app, approve the browser prompt and verify the right KSE conversation opens. Check the web profile fallback too. Repeat on a phone and with Slack uninstalled/launch permission declined. No test should send a message automatically.
