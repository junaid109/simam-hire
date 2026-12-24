# Design notes

*Built by Junaid Malik · Simam Digital*

## The look: a plant yard, not a template

Hire depots are concrete yards with steel racking, yellow plant and fleet numbers stencilled on every machine. The
theme takes its palette from that and nothing else:

| Token | Colour | Used for |
| --- | --- | --- |
| Concrete | `#eef0f1` | Page background |
| Slate | `#1f2933` | Text, the app sidebar, primary buttons |
| Steel | `#5b6670` | Secondary text, neutral meters, state dots |
| Plant yellow | `#f5b800` | Fleet-number plates, the "hire" action, today's marker. Never a status colour. |
| Alarm red | `#c2261c` | Alarms only |

Type is Simam Display for headings and Simam Sans for body text, both under the SIL Open Font Licence (the `OFL.txt` is
beside the font files). Fleet numbers, contract numbers and quote numbers are set as yellow **plates**, the one
memorable element, so a number reads like the plate on a machine in the yard.

## Grey with words

Statuses are grey pills with words: "on hire", "off hire, awaiting collection", "in the workshop". Colour is kept for
things someone must act on:

- an overdue return, an inspection overdue, a late going-out, an invoice past due,
- a failed job, a failing health check, a procedure that errored,
- a customer on stop.

If everything is coloured, nothing stands out. A KPI tile only turns red (`.kpi.is-alarm`) when its number needs
action, and its words say what to do.

## Three front ends, one app

| Area | Who | Shell |
| --- | --- | --- |
| Portal (`/`) | Customers | Top bar, catalogue cards, "my hires" |
| Back office (`/office`) | Counter, depot managers | Slate sidebar with live counts, depot switcher |
| System (`/system`) | Administrators | Same shell, system menu |

Every footer carries the watermark "Built by Junaid Malik · Simam Digital".

## Accessibility and security choices

- Labels on every input; hidden labels in the item tables; `aria-current` on tabs; visible focus.
- Server-side validation on every form; client validation is a convenience.
- A strict Content Security Policy (`style-src 'self'`): no inline styles or scripts. Meter widths are set by
  `site.js` from `data-meter` attributes.
- Antiforgery tokens on every POST through a global filter.
- Confirmation prompts only on actions that can't be undone: invoicing runs, credit notes, declines and waivers.
