# Sayyit.com..
Like Reddit and X, but users are given left/right scores that allow them to be the only moderators.  

No hidden algorithms (or hidden elites) determinine what is seen.  
You can choose to see only left, only right, or a mix of both. A true town square.  
  
## Default feed

Both signed-in and anonymous visitors are redirected from `/` to `/feed`. The feed displays non-deleted top-level posts from all authors, newest first, and loads more as the visitor scrolls. Ties are ordered by post ID. Signed-in visitors can create posts and vote; those actions remain authenticated.

`GET api/feed` is public and returns up to 20 posts by default (`limit` from 1 to 100). A response with more posts includes both `nextCreatedUtcTicks` and `nextPostId` as decimal strings to preserve 64-bit precision; pass these as `beforeTicks` and `beforePostId` to request the next page. Both cursor fields are null at the end. This keyset cursor keeps new posts inserted at the top from shifting older pages.

Each feed post includes nullable `leftReply`, `rightReply`, and `middleReply` summaries for non-deleted direct replies, selected newest first by creation time and then post ID, both descending. The newest Left and Right replies occupy their respective slots, with a placeholder for a missing side. Only when neither side has a reply does `middleReply` contain the newest Middle reply, displayed full width. The feed shows summaries rather than the full reply list; detail pages show the reply list. Summary bodies longer than 100 characters are trimmed to 100 characters, trailing whitespace is removed, and `...` is appended. Selecting a summary opens that reply's detail page.

The database schema uses nullable `content.Posts.ParentPostId` as a self-referencing foreign key and a filtered index for feed reply selection. Deploy the schema before the API version that reads this column or relies on the index. Review the existing destructive DACPAC post-deployment script as described below before deploying.

## Post API side
Post creation accepts an optional numeric `side`: `-1` for Left, `0` for Middle, or `1` for Right. Omitted values default to Middle; invalid values return HTTP 400. Post creation, detail, and recent-post responses include the stored `side`. This value is distinct from `LeftRightScore`.

The create-post form initially selects a side using the authenticated user's stored score: Left below -0.1, Center (Middle) from -0.1 through 0.1, and Right above 0.1. These thresholds apply directly to the stored -1 to 1 score. Users can change the selection before posting. The form retrieves the score through `GET api/me/score` each time it opens; if retrieval fails, it selects Center and displays a warning.

User and post left/right scores are stored and returned by the API as decimal values from -1 to 1. Multiply by 100 only when displaying a score as a percentage.

Deploy the existing database schema update adding `content.Posts.Side` before deploying an API version that reads or writes it.

Before deploying the normalized user-score schema, verify that all existing `auth.Users.LeftRightScore` values are between -1 and 1; resolve any out-of-range values before deployment. The database project's post-deployment script currently deletes and replaces posts, so review the DACPAC publish plan and do not run that script against data that must be preserved.

## Likes, dislikes, and post scoring

A signed-in user can have one active vote per post: like (`v = +1`) or dislike (`v = -1`). Selecting the same vote removes it; changing direction replaces it. The API rejects self-votes. Public post responses include like and dislike counts; the viewer's own vote is returned only by the authenticated vote endpoint.

New posts start at `tanh(k * Side)`: with the default `k = 0.1`, Left and Right start at -0.0997 and +0.0997, and Middle starts at zero. For Left, Middle, or Right posts, each vote records a response based on the voter's score `S` immediately before the action:

```text
r = v * beta * S
```

With the default `beta = 0.1`, a like from a user scoring -1 contributes -0.1, and a like from a user scoring -0.5 contributes -0.05, compared with -1 for a Left reply. Dislikes reverse the contribution's sign. These are ratios of contributions to the score input; the resulting score changes are only approximate ratios because of tanh and rounding.

A vote from a user whose score is exactly zero is recorded and counted, but contributes zero to the post's score regardless of post side or vote direction. It still records vote evidence and can affect the voter's own score. When the last vote and no eligible reply response remains, a post returns to its side-based starting score. A vote or reply does not necessarily change the rounded post score.

## Replies and combined post scores

Authenticated users can reply to any post, including another reply. The public post and feed APIs expose direct replies; `GET api/posts/{postId}/replies` retrieves a bounded newest-first page and `POST api/posts/{postId}/replies` creates a reply. The create request contains only trimmed reply text and a selected Side (`-1` Left, `0` Middle/Center, or `1` Right). The API derives the replier's own side from the stored -1 to 1 user score, validates the parent and identity, and computes every score update server-side.

Reply text must contain 1 to 1000 characters after trimming. A reply stores its selected Side and an audit snapshot of the replier's derived side at reply time. Left and Right replies add fixed response values of `-1` or `+1`; these values are not weighted by the replier's user score. Middle/Center replies add no response and leave the parent score unchanged. Reply insert and parent-score update occur in one transaction under the existing database-wide scoring lock. Concurrent writes cannot lose a later score update.

The combined post score sums the post's own side, weighted vote responses, and eligible direct-reply responses:

```text
S_n = tanh(k * (Side + sum(r_i)))
```

Here `Side` is -1, 0, or +1, and each `r_i` is an existing weighted vote response or a `-1`/`+1` Left/Right reply snapshot. For example, a Right post with one Right reply scores `tanh(0.1 * 2)`, rounded to `0.1974`. Middle replies are excluded. Parent Side never changes, only its score. Reply snapshots do not track later changes to the reply's own score. Replies without a stored snapshot are excluded. When no vote or reply response remains, the post returns to its side-based starting score. The existing DACPAC must deploy the reply snapshot columns and constraints before the API that reads or writes them.

The reply form uses the current user's derived side (-1 below -0.1, 0 from -0.1 through 0.1, +1 above 0.1) as the default. Its menu offers the user's side, Center, and the opposite side, or Left, Center, and Right for a Center user. Center replies display "Just a comment, won't affect the score." Only authenticated users can submit; anonymous users are prompted to sign in through the existing Entra ID flow.

## User scoring

Each vote captures `e = v * P`, where `P` is the post's score immediately before the vote. For each user, the API stores the sum of active vote evidence and active vote count. On post creation, a vote, or a change to an authored post's score, the affected user is recalculated from current non-deleted posts and stored vote evidence:

```text
N = post_count + alpha * vote_count
mean = (sum(authored post scores) + alpha * sum(vote evidence)) / N
user_score = (1 - exp(-lambda * N)) * mean
```

When `N` is zero, the score is zero. A zero-score Middle post provides zero evidence. Vote evidence is stored to four decimal places, matching the post score; post responses are rounded to eight decimal places and user and post scores to four, using midpoint rounding away from zero. Each vote's stored snapshots are removed before a replacement is applied. Snapshot values depend on the scores and settings at vote time: removal reverses the stored contributions, but the overall process is not order-independent. Existing test scores are not reset, though an affected score can change when recalculated.

### Configuration and operations

The API's default `Scoring` settings are `PostSensitivityK` (`k`, 0.1), `ConfidenceLambda` (`lambda`, 0.1), `VoteInfluenceOnUser` (`alpha`, 0.2), and `VoteWeight` (`beta`, 0.1). `InitialPostLean` is retained for compatibility with the existing vote audit record but no longer determines post scores. Override active settings in App Service using names such as `Scoring__PostSensitivityK`; remove obsolete external neutral-voter weight overrides.

The additive post-scoring formula changes how votes and replies influence post scores, which in turn affects author scores used for moderation. Existing scores and vote snapshots are not automatically recalculated; an affected post and its author are recalculated when a subsequent vote or eligible reply changes the post. Existing vote snapshots continue to use their original response until removed or replaced, so votes recorded under the previous formula can coexist with votes recorded under the new formula. Configuration changes likewise affect subsequent operations.

The database schema removes the former neutral-voter weight audit column. Stop the old API before deploying this schema, then deploy the new API; the old API cannot operate after the column is removed. Review the DACPAC publish plan and data-reset procedure first, including the destructive post-deployment script. Existing vote snapshots are not reset by this change.

Authenticated `PUT api/posts/{postId}/vote` sets a direction (`-1` or `1`); `DELETE` removes it; `GET` returns private vote state. Vote changes and score updates are transactional and audited. A database-wide application lock serializes voting and post creation across API instances; contention can limit throughput, and failure to acquire the lock is surfaced as an error. `VoteRateLimit:PermitLimit` defaults to 30 operations per `VoteRateLimit:WindowSeconds` (60); App Service uses the corresponding double-underscore names. This in-process limit is per API instance and is not sufficient to prevent coordinated voting or guarantee politically balanced moderation.

## Starting confidence

Each user's starting confidence `C` is calculated from email and phone verification, qualifying activity, qualifying posts, and prior responder confidence. The formula is `C = 0.05 * EMail + 0.25 * EPhone + 0.15 * A + 0.20 * P + 0.35 * R`, clamped and stored to four decimal places. Email and phone verification are placeholder false values until verification is implemented.

The `Confidence` settings default to `TauA=180`, `TauP=100`, `TauR=10`, `MinPostLength=20`, `RollingWindowDays=30`, `PairDiscount=0.5`, `RunTimeUtc=03:00:00`, and `BatchSize=500`. App Service overrides use names such as `Confidence__RunTimeUtc=03:00:00`.

The nightly worker in the API runs after the configured UTC time and processes missing snapshot rows in batches. It uses the previous UTC calendar snapshot for responder weights, is repeatable for the same date, and isolates individual user failures. The API host is not a durable scheduler; reliable unattended execution should later move this operation to an Azure Function or another durable timer.

A ban reset sets confidence to zero and records `BanResetUtc`. A day affected by a ban reset excludes the entire reset UTC calendar date from activity qualification. Qualifying posts and responses use the actual reset timestamp and no post with `IsDeleted=1` qualifies. Duplicate posts are trim-and-case-insensitive comparisons against earlier posts by the same user in `(CreatedUtc, PostId)` order.

Deploy the database schema before the API version that reads or writes confidence. The DACPAC adds `auth.UserActivityDays`, `auth.ConfidenceSnapshots`, confidence columns on `auth.Users`, and supporting post indexes.

Deploy the database schema before the API. Before reducing existing evidence column precision, check active vote and audit evidence for nonzero digits beyond four decimal places. If any exist, stop and plan a data migration: rounding active votes without reconciling user evidence sums would make vote reversals inconsistent, and rounding audit records would lose history. **The existing DACPAC post-deployment script deletes and recreates posts**; vote and audit foreign keys can prevent it from running, and it must not be run against data that must be retained. Review the publish plan and resolve the seeding strategy before deployment.