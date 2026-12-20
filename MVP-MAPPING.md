# Receipt Reader: current state and MVP mapping

Reviewed on 2026-12-12. Sections 1-4 describe the initial baseline; implementation progress is recorded below.

Current scope: **log in -> upload one image -> analyze -> create a user-owned receipt in SQL and preserve the original Azure JSON response -> return ONE structured, SAVED receipt draft -> user edits -> Save overrides the editable data in that receipt.** Receipts can also be entered manually and saved without analysis. Users can browse their saved receipts in batches. PDFs, original-image storage, groups, list view, sorting and filtering remain future work.

## 1. Recommended starting branch

**Start a new MVP branch from `master` at `d973f02`.**

Remote references were refreshed with `git fetch origin --prune`. The three newest distinct branches, ordered by their tip commit dates, are:

| Branch | Tip date | Commit | Assessment |
| --- | --- | --- | --- |
| `origin/WIP` | 2025-12-19 | `326b9b1` | Most recent development, but unfinished and contains definite compilation errors. |
| `master` / `origin/master` | 2025-10-21 | `d973f02` | Best controlled starting point. API compiles; frontend needs a small baseline repair. |
| `feature/msft-document-intelligance` | 2025-09-05 | `bb433e1` | Older experiment; less complete than master, with unresolved analysis configuration identifiers. Present locally, not as a current remote branch. |

`origin/feature/Receipt-editing` is older than these three. `origin` itself is a symbolic remote reference, not another branch.

WIP is four commits ahead of master, changing 99 files. Its additions include categories, measurement/language tables, item preprocessing, seeding, validation types, and receipt-from-image actions. Useful ideas exist, but they do not complete the MVP workflow:

- `ReceiptController.CreateFromImage` references undefined `isPublic` and calls a service overload with the wrong arguments.
- `ReceiptService` references undefined `languageCode`.
- Item validation still throws `NotImplementedException`.
- Receipt retrieval and updating remain commented out.
- The frontend save attempt double-serializes the receipt and ignores failure.
- Its receipt ingestion still goes through Blob Storage.
- It replaces the initial migration rather than supplying only additive migrations. Do not apply that history blindly to an existing database.

The older feature branch also uploads to Blob Storage, returns analysis as text, and has no connected frontend save flow. Its analysis service references undefined `apiKey` and `endpoint`.

**Why master:** it has a verified compiling backend and fewer unfinished changes to disentangle. Neither branch is a working MVP. Selectively adapt WIP's structured extraction ideas only where needed; defer its broader category/measurement refactor.

## 2. What the projects do now

### Web frontend

[RR.Frontend](RR.Frontend) is a Vue 3 / TypeScript / Vite application.

- [Router](RR.Frontend/src/router/index.ts): login, profile, receipts, product editor, and products routes. No authentication route guard.
- [Login view](RR.Frontend/src/views/LoginView.vue): posts email/password to `Account/Login`, saves the returned JWT, and navigates to receipts.
- [Auth store](RR.Frontend/src/store/authStore.ts): persists token and a separate authentication flag in browser localStorage. The flag does not validate token expiry.
- [Profile](RR.Frontend/src/views/ProfileView.vue): placeholder page and logout.
- [Receipts view](RR.Frontend/src/views/ReceiptsView.vue): navigates local receipt drafts, creates/removes drafts, previews an image, and exposes Save.
- [Photo capture](RR.Frontend/src/components/PhotoCapture.vue) and [cropper](RR.Frontend/src/components/ImageCropper.vue): select one image, preview/crop it, and emit a data URL. They do not upload it. PDF and multi-image selection are absent.
- [Receipt editor](RR.Frontend/src/components/ReceiptEditorComponent.vue): edits vendor, date, and item list; calculates total from quantity times unit price. The date picker starts with the year, then asks for the month, day, and 24-hour time with seconds. The selected value displays as `YYYY/MM/DD HH:mm:ss`.
- [Item editor](RR.Frontend/src/components/ReceiptItemEditor.vue): edits name, original recognized name, quantity, unit, and unit price.
- [Products page](RR.Frontend/src/views/ProductPageView.vue): shows hardcoded sample products, not database results.
- [API client](RR.Frontend/src/utils/ApiClient.ts): attaches bearer tokens and supports JSON GET/POST. It has no multipart upload or update helper.

### Backend and shared libraries

- [RR.API](RR.API): ASP.NET Core .NET 9 controllers, JWT authentication, Swagger, CORS, exception handling, dependency registration, and automatic database migration/seeding at startup.
- [RR.Service](RR.Service): account/token handling, receipt creation, product access, image storage, and Azure receipt analysis.
- [RR.Data](RR.Data): EF Core / SQL Server with Identity users, groups/permissions, receipts, receipt items, vendors/addresses, products/aliases/categories, and image metadata.
- [RR.Common](RR.Common): API-facing models and shared enums/helpers.
- [RR.Settings](RR.Settings): configuration types for database, JWT, Azure services, and Swagger.
- [HttpExceptions](HttpExceptions): HTTP-specific exception types, handled by the API error endpoint.

Current live backend capabilities include:

| Route | Current purpose |
| --- | --- |
| `POST /Account/Register` | Creates an Identity account and attempts to issue a JWT. |
| `POST /Account/Login` | Checks credentials and issues a JWT. |
| `POST /Account/RefreshToken` | Issues another token for the current user. |
| `POST /Receipt/Create` | Creates a receipt from structured JSON, not an uploaded document. |
| `POST /Image/Upload` | Stores the original file in Azure Blob Storage and image metadata in SQL. |
| `GET /Image/Url` | Retrieves a storage URI. |
| `POST /Product/GetFiltered` | Queries products with filtering/paging and visibility logic. |
| Address/vendor routes | Supporting lookup and address creation. |

[UploadController](RR.API/Controllers/UploadController.cs) has no live upload action on master or WIP. The active image upload is in [ImageController](RR.API/Controllers/ImageController.cs).

### Native app and other folders

- [RR.App](RR.App): .NET MAUI scaffold with a counter/home screen and login navigation, not a receipt application.
- [RR.App.Service](RR.App.Service): an API client whose exposed interface supports login only.
- [RR.App.Configuration](RR.App.Configuration): native API client configuration.
- [RR.App.Tests](RR.App.Tests): native/Appium scaffolding and OCR-related tests.
- [RR.Tests](RR.Tests): product visibility tests and an Azure analysis integration-style test. The analysis test requires configuration and a sample file and does not assert the requested receipt output.
- [RR.Configuration](RR.Configuration): no tracked implementation found.
- [RR.Donut](RR.Donut): no tracked implementation on the selected baseline; the older feature branch contains experimental Python Donut scripts. Not part of the current web/API workflow.

**Use the web frontend for this MVP; leave the MAUI and Donut work out of scope.**

## 3. Can a user complete the absolute MVP today?

**No. There are building blocks, but no connected end-to-end path.**

| Requirement | Master now | WIP difference |
| --- | --- | --- |
| Select one receipt image | Local selection/crop/preview exists. | Same basic flow. |
| Upload directly for analysis | Byte analysis exists internally, but no connected endpoint returns an editable receipt draft. | Image ingestion stores a blob and intends to save immediately. |
| Return structured analysis to FE | Analysis returns formatted text, not the editable receipt contract. | Structured extraction exists, but the controller/service flow is unfinished. |
| Edit the analyzed draft | Local editors exist, but receive no analysis response. | Same gap. |
| Save only after editing | Save handler is broken. | Save attempt double-serializes JSON and ignores failure. |
| Persist final data in DB | Structured JSON creation exists, but requires user/group/language handling and has persistence issues. | Expanded creation remains unfinished. |

Login is not an MVP requirement. Existing current-user checks must not block the single-user flow. The missing history/update endpoints and PDF/multi-image support identified below are backlog gaps, not MVP blockers.

### Current flows

```text
Web image selection -> crop/data URL -> local preview -> STOP

Web receipt fields -> localStorage drafts
                   -> broken Save handler

Separate API Image/Upload -> Azure Blob original + SQL image metadata

Separate internal Azure byte analysis -> formatted text, not saved receipt

Separate API Receipt/Create -> user/group checks
                            -> vendor/products/aliases
                            -> receipt/items in SQL
```

On WIP, the intended extra path is:

```text
Receipt/CreateFromImage -> Blob Storage + image metadata
                       -> storage URI -> Azure analysis
                       -> structured receipt -> SQL
```

That path is unfinished and does not match the MVP: analysis should return an unsaved draft, and originals should not be stored at this stage.

## 4. Concrete blockers and data-contract gaps

### Frontend persistence

1. Master's Save handler calls `account/login` with undefined `state.loginCre`; it cannot type-check and does not save a receipt.
2. WIP changes that to `receipt/create`, but supplies `JSON.stringify(receipt)` to a client that already JSON-stringifies the body. The backend receives a JSON string rather than a receipt object.
3. Save shows success without checking the result; the returned receipt ID/data are not adopted.
4. Receipt loading uses `receipts-draft-v1` in localStorage, never the API. This key is shared across accounts on that browser, and logout does not clear it.
5. Delete only removes a local draft.
6. The API client spreads JSON responses into objects. Array responses lose their array shape, which must be corrected before receipt-list loading.
7. PDF/multipart upload, upload progress/busy state, and analysis error handling are not implemented.

### Contracts and field persistence

- FE uses `receiptId?: string`; BE uses `id?: number`.
- FE uses `dateTime`; BE uses `transactionDateTime`. They are not mapped.
- FE has no receipt-level `language` or `groupId`, although creation/product alias processing uses them.
- Master's backend unit enum has different names from frontend strings; WIP changes units to objects while leaving frontend string units unchanged.
- FE exposes `originalRecognizedName`, but the current receipt item contract does not persist it.
- Receipt item DB IDs are not exposed in the current item DTO, making incremental editing harder.
- Current receipt totals are primarily computed from line items. There is no complete contract for recognized printed total, currency, tax, subtotal, discounts, or confidence. WIP introduces a DB total field but does not complete its extraction/DTO mapping.
- Money uses `float`/`double`; consider decimal amounts as part of the receipt contract work, with a deliberate database migration.

### Backend behavior

- Receipt GET/update methods and repository operations are absent, not merely disconnected frontend calls.
- Master rejects creation with no group because `EnsureCanEditOwn` treats the null group result as denied. A private personal-receipt path needs fixing.
- Creation requires receipt language or the user's default language. The frontend supplies neither, and has no settings UI to configure the default.
- Receipt creation launches product work with `Task.WhenAll` over a shared EF DbContext. Multiple items can trigger concurrent-operation failures.
- Vendor/product creation saves independently before the receipt save. Failures can leave partial supporting data; ingestion needs an atomic persistence boundary.
- Token creation assumes `UserRoles` is loaded/nonempty and takes the first role. Newly registered users are not explicitly reloaded with roles, so registration/token issuance needs verification and repair.
- Login exists in code, but that is not evidence of a successful current live login.
- API exceptions have a logging/error-response mechanism, but general `UnauthorizedAccessException` is not mapped to an HTTP-specific status by the error controller.
- The FE does not consume refreshed tokens from the response header.

### Analysis

- Master uses Azure Form Recognizer's `prebuilt-receipt` stream API, returning a human-readable string.
- Master's additional structured-parser method constructs objects but does not return/save them.
- WIP has a structured parser, but selects only the first analyzed document. It has unsafe assumptions about missing fields/units and adds duplicate measurement dictionary keys for repeated units.
- Neither implementation reconciles overlapping photos/pages of a long receipt or distinguishes repeated legitimate purchases from overlap duplicates.

## 5. Proposed MVP shape

### Absolute MVP checklist

- [x] Select and upload one JPEG/PNG image from the frontend.
- [x] Analyze the image directly with Azure and save the initial receipt and original analysis response in SQL.
- [x] Return the saved analysis to the frontend and load its fields and warnings into the editor.
- [x] Edit the displayed fields locally.
- [x] Save edits to the existing receipt without another analysis.
- [x] Verify edited values persist in a relational test database and the original analysis remains unchanged.
- [x] Enter and save a receipt manually, then edit and save that same receipt.

The completed integration has been tested using a captured Azure response, mocked API transport and relational SQLite tests; a live Azure + SQL Server end-to-end run remains outstanding.

### Flow

```text
Select ONE receipt image
 -> multipart request to API
 -> validate image type/signature and byte limit
 -> transient streams/bytes to Azure receipt analysis
 -> create receipt/vendor/products/items in SQL and preserve the original Azure JSON response
 -> return ONE structured, SAVED receipt draft with its database ID
 -> FE displays editable merchant/date/items
 -> user edits and clicks Save
 -> JSON update request with the edited draft and existing receipt ID
 -> validate and override that receipt's editable data atomically in SQL
 -> preserve the original Azure response without reanalyzing or creating a second receipt
 -> return the updated receipt
 -> FE confirms successful save
```

**Analysis immediately creates the receipt and its related records to the best of the parser's ability.** Incomplete recognition is returned with explicit warnings so the user can correct it. The original Azure JSON response is stored separately in `Receipts.OriginalAnalysisResponse`; later user edits must not overwrite it. Original image bytes are not stored.

**For the MVP, do not store the original image in Blob Storage, SQL, logs, or localStorage.** Short-lived in-memory previews are sufficient. Release/revoke previews after use. Storing original image/PDF bytes in SQL is a later improvement, not a permanent prohibition.

Azure still receives the document for analysis. Application-side no-storage does not establish Azure's processing/retention behavior; confirm the provider's applicable settings/policy before claiming that originals are never retained anywhere.

### Minimal proposed API surface

| Endpoint | Responsibility |
| --- | --- |
| `POST /Receipt/Analyze` | Accept one image, analyze directly, create the receipt and retain the original Azure JSON, then return the saved structured draft. Implemented. |
| `POST /Receipt` | Create a single-user receipt from manually entered fields. Implemented. |
| `PUT /Receipt/{id}` | Accept edited fields as JSON, validate, and update an existing single-user receipt without rerunning analysis. Implemented. |

The existing `POST /Receipt/Create` remains a separate manual-create route; it must not be used to save edits to an analyzed receipt because it creates another receipt. Receipt GET/list APIs are not MVP requirements; updating the immediately created receipt is.

Keep the existing merchant/date/item editor fields and align their FE/BE contracts. Do not expand the MVP into categories, catalog management, advanced confidence review, or additional financial fields.

### Single-user scope

No login, registration, group management, or per-user history is required. Adapt current-user/group/language dependencies only as necessary for this single-user save path; do not implement multi-user infrastructure now. Use this mode in a trusted/local deployment, not as an unrestricted public service.

## 6. MVP implementation map

| Area | Main files | Required work |
| --- | --- | --- |
| Upload/edit/save UX | [ReceiptsView](RR.Frontend/src/views/ReceiptsView.vue), [PhotoCapture](RR.Frontend/src/components/PhotoCapture.vue) | Single-image upload, response hydration, warnings, edit/save, busy and error states implemented. No history loading. |
| HTTP transport | [ApiClient](RR.Frontend/src/utils/ApiClient.ts) | Multipart analysis and JSON POST/PUT supported, with generic HTTP errors. |
| Editable data contract | [FE Receipt](RR.Frontend/src/DTOs/Receipt.ts), [FE ReceiptItem](RR.Frontend/src/DTOs/ReceiptItem.ts), [BE Receipt](RR.Common/Models/Receipt.cs), [BE ReceiptItem](RR.Common/Models/ReceiptItem.cs) | Analysis and update map receipt/item IDs, date, vendor, items, recognized name and units. |
| Receipt API | [ReceiptController](RR.API/Controllers/ReceiptController.cs), [IReceiptService](RR.Service/Interfaces/IReceiptService.cs) | Direct analysis/create and existing-receipt update actions implemented. |
| Model integration | [DocumentIntelligenceService](RR.Service/Services/DocumentIntelligenceService.cs) | Structured stream analysis and original JSON capture implemented; handles missing fields and rejects zero/multiple receipts. |
| Save/persistence | [ReceiptService](RR.Service/Services/ReceiptService.cs), [ProductService](RR.Service/Services/ProductService.cs), [ReceiptRepository](RR.Data/Repository/ReceiptRepository.cs) | Create/update use one save each; update preserves original JSON and avoids modifying shared vendor/product records. The single-user update permits unowned, ungrouped receipts. |
| Original image storage | [ImageService](RR.Service/Services/ImageService.cs), [DI configuration](RR.API/Configuration/DependencyIncejtionConfiguration.cs) | Bypass Blob Storage for analysis; remove unnecessary startup dependencies only where needed. Do not add image-byte persistence yet. |
| Tests | [RR.Tests](RR.Tests), [frontend tests](RR.Frontend/tests/receipt-analysis.test.mjs) | Analysis, relational edit/update, shared-record isolation and frontend request/mapping tests. |

Suggested order:

1. Repair frontend compilation and map the analysis response to editor fields. Done.
2. Add direct single-image analysis returning a saved structured draft with the original Azure JSON retained. Done.
3. Wire frontend image selection and saved analysis response into the editor. Done.
4. Implement updating the existing receipt from user edits, retaining its original analysis, and wire Save. Done.
5. Verify the complete flow and database contents against real Azure and SQL.

Defer all history/list/filter/PDF/original-storage/multi-user work, plus categories, catalog management, groups/sharing, MAUI, and Donut.

## 7. MVP acceptance checks

1. Upload one supported receipt image; analysis returns structured merchant/date/items that populate the frontend editors.
2. Analysis persists the receipt and related data plus the original Azure JSON before returning success. Abandoning the editor does not discard the saved analysis.
3. User edits merchant/date/item name/quantity/unit/price and can add/remove items before Save.
4. Save updates those edited values atomically on the same receipt ID, preserves the original analysis JSON, and does not call Azure again. Verify using a fresh database query, not a history UI.
5. Saved data remains in SQL after restarting the application.
6. Invalid uploads, analysis failures, and save failures show explicit errors; failed saves retain edits and do not show success.
7. Missing recognized fields can be corrected rather than causing parser crashes.
8. Original image bytes are not persisted in Blob Storage, SQL, browser storage, or application logs.
9. Multiple line items save without concurrent DbContext errors or orphaned supporting records.
10. The flow does not require multiple-user support, PDF support, receipt history, list views, filtering, or sorting.

## 8. Future improvements, in the requested order

| Order | Improvement | Scope |
| --- | --- | --- |
| 1 | Field- and item-specific problems | Attach errors, warnings and informational messages to the relevant receipt, vendor or item field; display each before the affected field or item. Show generic problems at the top. |
| 2 | View previous receipts | Retrieve and display previously saved receipt data. |
| 3 | List view | Browse saved receipts in a list. |
| 4 | Sort and filter | Add sorting/filtering to saved-receipt browsing. |
| 5 | Multiple images as a PDF for the same long receipt | Analyze multiple sections/pages into one receipt; reconcile overlaps without deleting genuine repeated purchases. |
| 6 | Save original image/PDF as bytes in the DB | Add binary persistence linked to the saved receipt, not Blob Storage. Decide retention and size limits at that stage. |
| 7 | Multiple-user support | Add account-scoped ownership, authentication, and access checks for saved data/files. |
| 8 | View older original images | Retrieve and display stored original images/PDFs alongside their extracted data. |

### Field- and item-specific problems

The current response has a flat `analysisWarnings` list displayed above the receipt. The future design should instead associate each applicable problem with its receipt, vendor or individual item and include its field name, severity (`error`, `warning` or `info`), and message. Display a field-specific problem before the relevant field or item, so it remains clear which item needs attention. Display generic problems, such as a failure to load an image, at the top of the page.

The suggested shape is a `problems` collection on the receipt, vendor and each item, conceptually keyed by field and severity. Choose a JSON-compatible representation when implementing it. This is future work, not a change to the absolute MVP or the current API.

Original-file viewing depends on step 6. No original-file recovery is possible for MVP receipts whose files were never stored, unless the user later provides them again.

## 9. Verification performed and limits

- Clean worktree at the start; no branch checkout or code changes.
- Refreshed remote references and inspected the three newest distinct branch tips and their relevant source/diffs.
- `dotnet build .\RR.API\RR.API.csproj --no-restore --nologo -v:q`: **passed**, 37 warnings, 0 errors on master.
- `npm --prefix .\RR.Frontend run type-check`: **failed**, `ReceiptsView.vue(96,5): Cannot find name 'state'` on master.
- WIP/older-feature compilation issues above were identified from source; those branches were not checked out or built.
- No live login/upload/database integration test was run. Starting the API automatically migrates/seeds the configured database, so it was not launched during this read-only assessment.
- No receipt images or PDFs were sent to Azure, and the external-analysis test was not run.

The commands above refer to the initial .NET 9 baseline. The user subsequently updated project targets and dependencies to .NET 11. The implementation was built and tested with the official .NET 11.0.101 SDK installed at `C:\Users\ligvi\.dotnet-sdk-11`; dependency updates were preserved.

## 10. First implementation step: direct image analysis

Implemented:

- `POST /Receipt/Analyze`, multipart form field `image`, without login.
- JPEG/PNG inputs up to 10 MiB, with MIME/signature checks. Empty, unsupported, oversized, zero-receipt, and multi-receipt inputs fail explicitly.
- Direct stream submission to Azure `prebuilt-receipt`; no Blob Storage calls or image records.
- Structured merchant/date/items extraction, including quantity/unit-price fallback with explicit analysis warnings.
- Immediate persistence of the receipt/vendor/products/items in one `SaveChangesAsync` call.
- Responsibility boundaries: ReceiptAnalysisService validates/uploads and delegates to ReceiptService. ReceiptService constructs and persists receipts, delegating product construction to ProductService. No vendor or receipt-item service currently exists, so those parts of the receipt graph remain in ReceiptService.
- Original completed Azure response JSON stored verbatim in nullable `Receipts.OriginalAnalysisResponse`.
- HTTP 201 response containing the saved receipt ID, editable fields, and `analysisWarnings`. The raw JSON is retained in SQL rather than included in the frontend response.
- An additive migration for the new column; no replacement of existing migrations.
- The original text-analysis method remains available for its existing integration test.

Example request from PowerShell:

```powershell
curl.exe -k -X POST "https://localhost:5001/Receipt/Analyze" `
  -F "image=@C:\receipts\receipt.jpg;type=image/jpeg"
```

`-k` is only for a local development certificate. Azure endpoint/key and SQL configuration are still required to run the API. Startup applies pending migrations as before.

Validation:

- API builds on .NET 11 with zero errors. The dependency upgrade required adapting Swagger's security configuration to the newer OpenAPI API.
- Ten focused tests pass using a simulated Azure HTTP response and EF's in-memory provider: direct bytes, original JSON retention, fresh-context persistence, incomplete recognition, rejected uploads/receipt counts, and Azure failure.
- Final combined run including the existing product visibility test: eleven passed. Generated migration SQL was verified to add only the response column and migration-history entry.
- Restore reports a high-severity advisory for transitive `Microsoft.Bcl.Cryptography` 10.0.2 after the dependency upgrade; no unrelated dependency remediation was made in this step.
- No images were sent to live Azure and no configured SQL database was migrated during validation. Real Azure/SQL integration remains unverified.
- The existing-receipt edit/save endpoint and frontend upload wiring were added in subsequent steps below.

Authentication assessment: Identity account/password handling, JWT issuance/validation, account endpoints, and frontend token storage are present. They are substantial scaffolding, not a verified complete login flow: token issuance assumes loaded/nonempty role navigations, personal receipts are blocked by null-group permission handling, and frontend expiry/refresh handling is incomplete. Authentication remains deliberately outside this single-user analysis flow; existing account functionality is unchanged.

## 11. Frontend analysis loading

- The receipt page submits one selected/captured JPEG or PNG as multipart `image` to `POST /Receipt/Analyze`, then loads the returned saved ID, vendor, date, items and warnings into the editor.
- The existing photo/crop flow remains; camera startup now waits for the video element, and unsupported file types are rejected.
- Analysis shows progress and errors. A network/invalid-response error warns that the server might already have saved the analysis, to discourage accidental duplicate submissions.
- The generic API client reports transport/HTTP/response errors without receipt-specific wording; the receipt view adds analysis-specific retry guidance.
- Original image data is only held for the current browser preview; it is not written to localStorage or the database. Existing local drafts can still be read but are not receipt history.
- At this step Save was disabled; the subsequent step implements it. Refreshing still loses unsaved edits, and existing analysis records cannot yet be reloaded through the UI.
- API error responses now include the exception message when an HTTP exception's `Errors` collection is empty.
- Validation: frontend production build/type-check and three focused frontend tests pass; ten backend analysis tests pass. Browser checks exercised success and error responses plus the supplied sample JPEG using a locally intercepted, mocked API response. No receipt image was sent to Azure, and no live SQL/Azure integration was run.

## 12. Editing and saving the analyzed receipt

- `PUT /Receipt/{id}` validates and updates the same single-user analyzed receipt, its vendor/address/headquarters, date and item fields. Item IDs let the server distinguish edits, additions and removals. The original Azure JSON is not modified and no analysis request is made.
- Changed vendor/product information is saved as a new related record rather than changing a catalog record that another receipt may use. Earlier related records are retained; cleanup/deduplication is not part of this step.
- The receipt editor sends the selected receipt's edited data; controls are disabled during a request. Failed saves retain the edits and display an error, and success is cleared when further edits are made. Manual receipt creation was added in the subsequent step.
- Receipt item `originalRecognizedName` is persisted in a nullable SQL column via an additive migration. Existing rows without the new value remain null; newly analyzed receipts initialize it from the recognized name.
- The update is deliberately limited to unowned, ungrouped receipts. There is no authorization or multi-user isolation for this local single-user flow; do not expose it publicly.
- Validation uses SQLite in-memory as a relational database, including fresh-context reads, repeated updates, add/remove items, preserved original JSON and shared vendor/product isolation. Browser success/failure checks use a mocked API. Live Azure and SQL Server end-to-end validation remains outstanding.

## 13. Manually entered receipts

- Save creates a receipt from typed fields with `POST /Receipt`; the returned receipt and item IDs are used for later `PUT /Receipt/{id}` updates. No image or analysis is required.
- Manual and analyzed receipts share the same single-user update path. Original analysis JSON remains null for manual receipts and unchanged for analyzed receipts.
- A failed save keeps edits in the editor. If a creation response is lost or invalid, the page warns that the receipt may already have been saved before retrying.
- Validation: 15 backend tests and 5 frontend tests pass; the API and frontend build. A browser check with mocked API responses verified create, subsequent update and failed-save edit retention. Live SQL Server and Azure remain unverified. The native test project now targets .NET 11, but its .NET 9 service dependency still references the .NET 11 common project; its Appium/OCR prerequisites are also separate from the web MVP.

## 14. Capturing an Azure response

- The explicit `ExtractReceiptDataFromImageAsync_ShouldReturnResult` test sends the sample image to Azure and saves the complete original JSON response before checking the formatted result.
- The response is saved locally as `RR.Tests/Fixtures/azure-receipt-response.json`. It can contain receipt details, so the file is Git-ignored; review and sanitize it before sharing.
- Run the explicit capture test locally with configured Azure credentials when sharing the sample with Azure is acceptable:

  ```powershell
  $env:DOTNET_ROOT = "$env:USERPROFILE\.dotnet-sdk-11"
  & "$env:DOTNET_ROOT\dotnet.exe" test .\RR.Tests\RR.Tests.csproj --filter 'FullyQualifiedName=RR.Tests.DocumentIntelligenceServiceTests.ExtractReceiptDataFromImageAsync_ShouldReturnResult'
  ```

- Backend analysis, saving, editing and validation tests replay this captured response offline and verify persisted values using SQLite. The incomplete-result and Azure-failure cases retain synthetic responses to exercise those specific conditions.
- The fixture is required by these tests and remains Git-ignored; if it is missing, the tests fail with instructions to capture it locally. Do not share it without reviewing its contents.
- Validation: 15 backend tests pass using the captured response. The live capture test is explicit and was not rerun as part of this verification; no additional Azure request was made.

## 15. Frontend dependency update and database configuration

- Updated the frontend's Vue, router, Vite, ESLint and TypeScript tooling, and migrated ESLint to flat configuration. TypeScript 7 provides `tsc`; Vue tooling uses the side-by-side TypeScript 6 compatibility API.
- The frontend requires Node `^22.16.0 || ^24.0.0 || >=26.0.0`. Both npm and Yarn lockfiles were updated.
- Database configuration now reads `ConnectionStrings:ReceiptReaderDatabase` from the correct section and fails clearly if it is missing. Starting the API still migrates the configured database.
- Validation: frontend production build, Vue and TypeScript checks, 5 frontend tests and 15 backend tests pass. ESLint passes with four existing warnings. The API builds; a browser check with mocked API responses verified creating and updating a receipt. Live SQL connectivity was not tested.
- The follow-up npm-run-all2 8 update keeps the development/build scripts compatible with Node 22.16. `yarn dev` serves the app successfully on Node 22.16; `yarn build` and `yarn test` also pass on that runtime.

## 16. Frontend legacy cleanup

- Removed unused Bootstrap Vue 2 and the obsolete Cropper type stub. Cropper now uses its current `destroy()` method when recreated or closed.
- Login uses the same generic JSON request and explicit error handling as receipt operations; the older response-shaped HTTP client and its unused error DTO were removed.
- Frontend tests cover JSON login requests, HTTP failures and GET array/query handling. Browser checks used mocked login responses and a synthetic image; no real credentials or receipt images were sent.

## 17. Azure analysis response logging

- Every completed Azure receipt analysis logs its raw JSON response at Debug level through `DocumentIntelligenceService`; Development configuration enables that category.
- The response can include receipt/vendor details and item prices. These logs are intended for local debugging; review logging and retention settings before enabling similar output outside Development.
- A backend test verifies the raw JSON is logged. Backend receipt analysis/persistence tests pass.

## 18. User-owned receipts and history

- Receipt endpoints require a valid JWT. Manual and analyzed receipts are assigned to the signed-in user; updates and history are restricted to that owner. Receipt items inherit access from their receipt; newly created receipt products have no user or group owner. Group features are not implemented here.
- `GET /Receipt` returns up to ten receipts in descending ID order. Its optional `beforeId` cursor retrieves the next page, and `nextCursor` is omitted when there are no more. `POST /Receipt/Create` uses the same personal-receipt creation path as `POST /Receipt`.
- The frontend requires login for receipts, loads history on entry, and fetches another page when navigating past the last loaded receipt. Loaded receipts and unsaved edits remain in memory during navigation, but not after leaving the view or refreshing. Account changes remount the view, so cached receipts are not shared across users.
- The old shared localStorage draft is no longer loaded. At this step, only unsaved drafts could be discarded; saved-receipt deletion was added later. The products page no longer displays sample products.
- JWT creation loads Identity roles explicitly and also works for accounts without roles. Missing or invalid authentication is rejected. Token expiry still requires logging in again; automatic refresh headers are not consumed by the frontend.
- The two existing unowned personal receipts in the configured local database were assigned once to the account specified by the user. No automatic ownership assignment is performed for other databases.
- Validation: 17 backend tests pass, including Identity login, role-less tokens, owner isolation, keyset pagination and saved-analysis persistence; the explicit live Azure test was not run. The API builds to an isolated output directory because an existing API process locks its normal output. The frontend build and five tests pass; a mocked browser check covers login, paging, unsaved edits and switching accounts. No live Azure request was made.

## 19. Deleting receipts

- The receipt editor can permanently delete a saved receipt after confirmation. The authenticated `DELETE /Receipt/{id}` removes only the owner's receipt and its items, including the saved analysis response; shared vendors and products are retained.
- Unsaved drafts can still be discarded locally. A failed deletion leaves the receipt in the editor and displays an error. When the last loaded receipt is removed, the next history page is loaded if available.
