# QA Verification Checklist

## 1. Getting Started

Clone the repository and run:

```bash
docker compose up -d --build
```

Open http://localhost:8080.

No additional infrastructure configuration or cloud account
is required for the default local deployment.

Check the container status:

```bash
docker compose ps -a
```

| ID | Check | Expected result |
| --- | --- | --- |
| ENV-01 | Start from a clean repository | Application builds and starts |
| ENV-02 | Inspect migrator container | Exited with code 0 |
| ENV-03 | Inspect storage-init container | Exited with code 0 |
| ENV-04 | Open /health/live | Healthy |
| ENV-05 | Open /health/ready | Healthy |
| ENV-06 | Open application | Comments page is available |
| ENV-07 | Start with an empty database | Empty list is displayed correctly |

## 2. Comment Creation and Validation

Use a valid CAPTCHA when submitting a valid comment.

| ID | Check | Expected result |
| --- | --- | --- |
| COM-01 | Submit valid user name, email and text | Comment is created |
| COM-02 | Leave home page empty | Comment is created |
| COM-03 | Enter a valid HTTPS home page | Comment is created |
| COM-04 | Leave user name empty | Validation error |
| COM-05 | Enter Cyrillic characters in user name | Validation error |
| COM-06 | Enter spaces or special characters in user name | Validation error |
| COM-07 | Leave email empty | Validation error |
| COM-08 | Enter an invalid email | Validation error |
| COM-09 | Enter an invalid home page URL | Validation error |
| COM-10 | Leave comment text empty | Validation error |
| COM-11 | Submit whitespace-only comment text | Validation error |
| COM-12 | Refresh after successful submission | Comment remains available |

## 3. Nested Comments

| ID | Check | Expected result |
| --- | --- | --- |
| NEST-01 | Create a root comment | Comment appears in root list |
| NEST-02 | Reply to a root comment | Reply belongs to the root comment |
| NEST-03 | Reply to an existing reply | Nested reply belongs to its parent |
| NEST-04 | Expand a comment with replies | Direct replies are displayed |
| NEST-05 | Collapse replies | Nested content is hidden |
| NEST-06 | Refresh and reopen the thread | Hierarchy is preserved |
| NEST-07 | Inspect root list | Replies are not displayed as root comments |

## 4. Sorting and Pagination

Use an existing dataset or create comments with different
user names, email addresses and creation dates.

Pagination verification requires more than 25 root comments.

| ID | Check | Expected result |
| --- | --- | --- |
| LIST-01 | Open comments page | Newest root comments appear first |
| LIST-02 | Sort by user name ascending | Ascending user name order |
| LIST-03 | Sort by user name descending | Descending user name order |
| LIST-04 | Sort by email ascending | Ascending email order |
| LIST-05 | Sort by email descending | Descending email order |
| LIST-06 | Sort by creation date ascending | Oldest comments appear first |
| LIST-07 | Sort by creation date descending | Newest comments appear first |
| LIST-08 | Open a page with at least 25 available comments | Exactly 25 root comments |
| LIST-09 | Navigate to the next page | Next page is displayed |
| LIST-10 | Navigate to the previous page | Previous page is displayed |
| LIST-11 | Open the last page | Remaining comments are displayed |

## 5. CAPTCHA

| ID | Check | Expected result |
| --- | --- | --- |
| CAP-01 | Open comment form | CAPTCHA image is displayed |
| CAP-02 | Refresh CAPTCHA | New challenge is generated |
| CAP-03 | Submit an incorrect answer | Submission is rejected |
| CAP-04 | Submit a correct answer | Valid comment is accepted |
| CAP-05 | Submit without CAPTCHA answer | Submission is rejected |
| CAP-06 | Reuse a consumed CAPTCHA through the API | Submission is rejected |
| CAP-07 | Submit an expired challenge through the API | Submission is rejected |

CAPTCHA challenges expire after 300 seconds.

CAP-06 and CAP-07 are also covered by backend validation
and integration testing.

## 6. XHTML and Safe Rendering

| ID | Check | Expected result |
| --- | --- | --- |
| XHTML-01 | Submit plain text | Text is displayed |
| XHTML-02 | Submit supported strong markup | Text is displayed in bold |
| XHTML-03 | Submit supported italic markup | Text is displayed in italics |
| XHTML-04 | Submit supported code markup | Code formatting is preserved |
| XHTML-05 | Submit a supported HTTP or HTTPS link | Link is rendered safely |
| XHTML-06 | Submit malformed XHTML | Validation error |
| XHTML-07 | Submit unsupported script elements | Submission is rejected |
| XHTML-08 | Submit event handler attributes | Submission is rejected |
| XHTML-09 | Submit an unsafe link protocol | Submission is rejected |

Example of supported formatting:

```html
<strong>Bold text</strong>
<i>Italic text</i>
<code>var value = 42;</code>
<a href="https://example.com" title="Example">Example</a>
```

## 6.1. Comment Editor

| ID | Check | Expected result |
| --- | --- | --- |
| EDIT-01 | Use italic formatting button | Italic markup is inserted |
| EDIT-02 | Use strong formatting button | Strong markup is inserted |
| EDIT-03 | Use code formatting button | Code markup is inserted |
| EDIT-04 | Use link formatting button | Link can be inserted |
| EDIT-05 | Open comment preview | Formatted content is displayed |
| EDIT-06 | Change comment text and inspect preview | Preview reflects the updated text without reloading the page |

## 7. Attachments

### Images

Use JPG, PNG and GIF files within the supported upload limits.

| ID | Check | Expected result |
| --- | --- | --- |
| IMG-01 | Upload a JPG image | Comment and attachment are created |
| IMG-02 | Upload a PNG image | Comment and attachment are created |
| IMG-03 | Upload a GIF image | Comment and attachment are created |
| IMG-04 | Upload an image larger than 320 x 240 | Processed image fits within 320 x 240 |
| IMG-05 | Upload a smaller valid image | Image is processed successfully |
| IMG-06 | Inspect processed image | Aspect ratio is preserved |
| IMG-07 | Open processed image | Lightbox is displayed |
| IMG-08 | Close lightbox | Comments page remains available |
| IMG-09 | Upload image larger than 10 MiB | Upload is rejected |
| IMG-10 | Upload corrupted image | File is rejected or processing fails safely |

### Text Files

| ID | Check | Expected result |
| --- | --- | --- |
| TXT-01 | Upload valid TXT file | Attachment is created |
| TXT-02 | Open ready text attachment | Text file is available |
| TXT-03 | Upload TXT larger than 100 KiB | Upload is rejected |
| TXT-04 | Upload unsupported file format | Upload is rejected |

### General

| ID | Check | Expected result |
| --- | --- | --- |
| ATT-01 | Submit without an attachment | Comment is created normally |
| ATT-02 | Monitor attachment processing | Status changes as processing completes |
| ATT-03 | Refresh after processing | Attachment remains available |
| ATT-04 | Attach a file to a nested reply | File belongs to the correct reply |

## 8. Real-Time Updates

Open the application in two browser tabs.

Keep the default newest-first sorting and the first page
selected when checking new root comments.

| ID | Check | Expected result |
| --- | --- | --- |
| RT-01 | Create a root comment in the first tab | Second tab receives the update |
| RT-02 | Add a reply to a visible expanded thread | Thread receives the relevant update |
| RT-03 | Submit an image attachment | Status updates without full page reload |
| RT-04 | Wait for successful processing | Processed attachment becomes available |

## 9. Responsive Interface

Use browser developer tools to inspect different viewport sizes.

Suggested widths: 1440 px, 768 px and 375 px.

| ID | Check | Expected result |
| --- | --- | --- |
| UI-01 | Desktop layout | Content and controls remain accessible |
| UI-02 | Tablet layout | Layout adapts to available width |
| UI-03 | Mobile layout | Form and comments remain accessible |
| UI-04 | Long comment text | Text wraps correctly |
| UI-05 | Deeply nested replies | Thread remains navigable |
| UI-06 | Image preview on mobile | Preview fits available screen space |

## 10. Data Persistence

Create comments and attachments before running these checks.

```bash
docker compose stop
docker compose up -d
```

| ID | Check | Expected result |
| --- | --- | --- |
| DATA-01 | Restart application | Existing comments remain available |
| DATA-02 | Inspect existing replies | Comment hierarchy is preserved |
| DATA-03 | Open existing attachment | Stored attachment remains available |
| DATA-04 | Submit a new comment | Application continues working |

Do not use `docker compose down -v` unless intentionally
removing all persisted application data.

## 11. Automated Verification

Backend tests:

```bash
dotnet test backend/Comments.slnx --configuration Release
```

Frontend verification:

```bash
cd frontend
npm ci
npm run build
npm run lint
```

These commands require local development SDKs.

See the [performance report](../performance/README.md)
for reproducible performance scenarios and results.

## 12. Reporting Issues

Please include:

- Checklist item identifier
- Steps to reproduce
- Expected result
- Actual result
- Browser and operating system
- Screenshot, when applicable
- Relevant container logs, when applicable

Container diagnostics:

```bash
docker compose ps -a
docker compose logs --tail 100 api
docker compose logs --tail 100 worker
docker compose logs --tail 100 frontend
```

Avoid including real credentials or private user data
in issue reports.

## Notes

The checklist describes expected behavior.

It can be used independently of previously executed
developer tests.

Run scenarios at a normal manual testing pace to avoid
triggering application rate limits.

## 13. Final Review Improvements

### Real-time updates

- SignalR notifications are coalesced with a two-second interval.
- Automatic refresh waits for the active request to finish.
- Newly submitted replies outside the current cursor page
  display a confirmation until their page is loaded.

### SignalR protection

Nginx applies the following limits to the hub endpoint:

- 5 requests per second per IP, with a burst of 20.
- 10 concurrent active connections per IP.
- 200 concurrent active connections in total.
- HTTP 429 when a configured limit is exceeded.

These values should be adjusted for production workloads.

### Optional Cloudflare Tunnel demonstration

For the isolated dzen-comments-demo Compose project,
Windows users can enable original visitor IP restoration
by executing the following PowerShell script:

    .\infrastructure\nginx\enable-demo-real-ip.ps1

Run the script again after recreating the frontend container.

The script validates the Docker project, gateway and loopback
port binding before configuring Nginx.

This configuration assumes a trusted local host.
Do not expose the origin port publicly or reuse this trust
configuration for an unrestricted production deployment.

The standard Docker Compose environment does not require
Cloudflare Tunnel.
