# Try the Atlas Studio demo

Open [index.html](index.html) in a browser with style.css and demo.js beside it. No build or server is required. Start with the Pipeline view. Narrow screens start in List. All names and conversations are fictional. Nothing is sent or saved to a service. Use Reset demo or reload to start again.

## Five-minute walkthrough

1. Filter to **Telegram** and **Overdue**. Open **Malika Karimova**. She asks about a measurement visit.
2. Choose **Draft reply**, change the text and choose **Review reply**. Check recipient, bot and words. Try **Edit reply**, then review again. Only **Simulate send** inserts an outgoing message.
3. Complete the original task, then schedule another for 15:00 on 15 December 2026. Add a note. It should appear below the conversation and stay out of the reply.
4. Choose **Contacted** and **Move deal**. Clear the filters to see the moved card. Check Tasks and Today. The open value is still 61,100,000 UZS.
5. Return to the deal, select **Won**, check how many tasks would be cancelled and confirm. Today should show 49,100,000 UZS open and 35,800,000 UZS won. The closed card has no reply composer.
6. Create a manual deal without a quote. Try to win it, go back and add a value. Check that this deal has no Telegram action.

## What this tests

This is a local interaction study using a fixed clock, whole UZS, one sample deal per contact and canned suggestions. Search and filters affect Pipeline only. Its headline always gives workspace totals. Lane counts reflect filters. The demo groups future tasks under Later and keeps sample order. It has no account or team management, real persistence, provider calls, AI summaries, live webhook, integration failures or production privacy controls. The [product spec](../SPEC.md) governs the intended application.
