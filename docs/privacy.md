# How pilot data would be handled

**Draft for a pilot owner.** This describes the intended product. The [offline demo](prototype/README.md) uses sample records and temporary in-page memory. It has no account system or provider connection.

## What the team can see

The business shares one workspace. Its owner and members can see the same customers, notes, deal amounts, supported bot messages and tasks. Assignment identifies who should act next. A team note stays out of the customer's Telegram conversation. It may be selected for an AI request when assistance is enabled.

The service keeps an account and membership history to identify who entered information. Removing a teammate ends access and keeps the records they created. Deleting an unused contact is separate from removing linked customer history.

## What leaves the service

- **Telegram** delivers supported private messages sent to the connected bot and receives confirmed replies and the destination chat identifier. MiniCRM does not import staff members’ personal conversations. Disconnecting the bot stops its use here. It does not remove messages already held by Telegram.
- **OpenAI** receives selected text for summaries or drafts if enabled and requested. An operator can work without it. A generated draft is temporary until deliberately used. Review the [API data controls](https://platform.openai.com/docs/guides/your-data) including monitoring logs and endpoint-specific retention before enabling it.
- **Hosting and backup providers** may store records and encrypted recovery copies. Operational logs should contain technical outcomes without customer text, email addresses, bot tokens or request bodies.

## Before enrolling a business

Document the operator and contact person, purpose, data categories, basis for processing, notices in the required languages, infrastructure and processor locations, retention and deletion schedule, and which rights requests the business handles. Review cross-border transfers, database registration and storage requirements with local counsel against [Uzbekistan’s personal data law, especially articles 15, 20 and 27¹](https://lex.uz/docs/4396428). Check the current official text for the specific data and service. This draft does not establish compliance.

A customer request goes to the business's named contact. Verify identity and workspace, record the request privately, find linked notes, messages, deals and backups, determine permitted correction, export or erasure and document the outcome. Use an authorized procedure that preserves unrelated data and prevents erased records returning on restore. Agree backup expiry and provider handling before collecting live data. Until that review is complete use fictional examples.
