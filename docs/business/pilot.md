# Pilot validation and economics

## Recruit before expanding

Interview ten independent businesses. Start with teams quoting furniture, interiors or repairs in Uzbekistan. Include teams that use personal Telegram chats to measure the cost of switching. Speak to both a decision maker and a salesperson where possible. Count businesses once. No interviews are recorded yet.

1. Ask them to reconstruct the last missed inquiry without disclosing a customer's identity. Where did it land, who noticed, what was promised and how was the outcome recorded?
2. Count inquiries last week by bot, personal Telegram, calls and other channels. Ask who controls the bot, where it is advertised and whether it already forwards messages elsewhere.
3. Observe their present quote and reminder process. Record handoffs, elapsed time and where a duplicate or missed reply could occur. Ask which language they actually write in.
4. Give them the [fictional case](../prototype/README.md). Without coaching, ask them to find Malika, answer, schedule a callback and close the sale. Ask what they believe the send button did.
5. Ask what tool or expense this replaces, who approves spending, which data must stay local and whether an external draft service is acceptable. Offer a dated trial with a named operator and ask for a concrete paid next step.

Use one private row per business with a code, segment, team size, channels, missed example, measured baseline, demo completion/time, privacy blocker, quoted terms, commitment and next date. Keep real names, chats and contracts out of Git.

## Proposed decision thresholds

| Signal | Calculation | Decision |
| --- | --- | --- |
| Workflow fit | Businesses reporting a recent miss and willing to route leads through a bot / 10 | Below 3, investigate the channel before adding more bot features |
| Usability | First five operators completing the demo unaided within five minutes | Fewer than 4, watch the failed step and revise it |
| Activation | Workspaces with a verified inquiry, confirmed reply and scheduled task in the first 24 hours / onboarded workspaces | Review every failure individually |
| Follow-up coverage | Open deals with a pending linked task / all open deals at daily close | Compare week two with baseline. Show no sample for zero open deals |
| Paid intent | Distinct businesses agreeing to a specific monthly amount and start date | Seek two commitments before building billing |

Track received-to-first-provider-acceptance time for Telegram deals separately. Report the median for answered deals and count unanswered deals beside it. Sample with the owner's permission. Do not infer reads or customer satisfaction from provider acceptance.

## Offer and costs

Test one simple manually billed pilot offer first, for example the equivalent of **USD 39 per workspace per month for up to ten users**, with bounded AI use. Agree the actual local amount and terms in writing. No currency conversion is implied by CRM deal values. Test objections to price, setup and data handling separately.

| Original hypothesis | Seats | What to test later |
| --- | ---: | --- |
| Starter · USD 19/month | 3 | Whether basic contacts, pipeline and tasks alone have value |
| Business · USD 39/month | 10 | Incremental value of Telegram and draft assistance |
| Pro · USD 79/month | 30 | Demand for higher usage, reports and automation |

These are research offers. There is no entitlement engine. At 10 paying teams at USD 39, gross monthly receipts would be USD 390 before costs. Estimate contribution by subtracting hosting, backups, provider usage, support hours × hourly cost, acquisition and payment costs. Record actual token usage and cost per activated team before raising quotas. Never count a won customer deal as MiniCRM subscription income.

## First week with a team

Agree contact and support hours, set a baseline, train one owner with synthetic data, then invite one salesperson. After the [release checks](../releases/pilot.md), route a small share of inquiries to the bot. Check missing and duplicate events daily against the operator's count. At day seven review unresolved work and draft corrections. At day fourteen record renewal, cancellation or another bounded experiment. Keep a manual callback list during the transition.
