# Date picker page

## Why

Nothing in the gallery or Tempo has a calendar, although a date picker is among the most common controls in a business app and one where motion carries meaning: which way the month went, which level is open, what a range covers. It is also a good test of interruption, since a range preview is retargeted by every pointer move. The request was for time and calendar animations an app would really ship, not ones that only show off.

## What

A Demo page, `--page date-picker`, in the UI section under a new subheading, Date & time. It holds two calendars side by side, stacked on a phone, both the same sample control, `MonthCalendar`:

- **Date.** One day is picked. The pill glides to it, and a line under the calendar says the date and how many days away it is, its digits rolling.
- **Range.** The first click starts a range, the pointer previews its end and the second click sets it. The band runs along the weeks the way a text selection does. Presets (Next 7 days, This month, Next 30 days) move the same band, and the number of nights rolls.

Both calendars share:

- **Paging.** The new month comes in from the side it lies on while the old one leaves by the other. The month name follows, and the year's digits roll only when the year changes.
- **Height.** A month spans four to six weeks. The calendar eases between the heights, so what is below never jumps.
- **Zoom.** The title goes from days to months to years, each level shrinking into the next one out, and a choice goes back in.
- **Keyboard.** The arrows move by day and week and cross into the next month, Page Up and Page Down change the page, Enter picks and Escape returns to the days.

Under reduced motion the pill, the band and the height land at once and the pages crossfade. The library does not change.

## Decisions

- **A sample control, not a library one.** Reason: a date picker is mostly calendar rules, cultures and looks, none of them Presto's subject, and Avalonia already ships `Calendar` and `CalendarDatePicker`. Rejected: restyling Avalonia's `Calendar`, whose template swaps its day buttons in place, which leaves nothing to enter or exit.
- **The pages are swapped in one `Border` with `Animate.ContentSize`, `Presence.Exit` and `Presence.Enter`.** The direction picks the two recipes at each swap. Reason: it eases the height and allows a click mid-flight, which retargets the height from where it is drawn. Rejected: a `Carousel` or `TransitioningContentControl`, which take the larger page's height through the transition.
- **A page moves 48 DIPs while it fades, not its whole width.** Reason: it says which way time went, stays calm when someone clicks through a year, and needs no clip. Rejected: staggering the day cells, which makes every click wait.
- **The day pill is `Selection.Indicator` on a `ListBox`.** Reason: it is what the library offers for this, and it follows resizes and reduced motion by itself.
- **The band is one control with two animated numbers, the first and last day as positions in the month.** Each week draws its share of the span. Reason: wrapping across weeks then needs no code of its own, and a pointer move only retargets two tweens. Rejected: an element per week, whose edges would have to be sequenced by hand.
- **Days of the neighboring months are left out.** Reason: a day would otherwise appear on two pages, and a pick on one would have to change the page too. A range that goes on past the month reaches the edge of its first or last day.

## Spec changes

None: no library behavior changes, and no spec owns sample code. The decisions go to the Gallery list in ARCHITECTURE section 5.

## Tasks

1. `CalendarMonth` (weeks, first column, day positions), with unit tests over both common first days of the week and a leap February.
2. `RangeBand` and `MonthCalendar`.
3. `DatePickerPage` and its nav entry, with page tests: height easing between months of different lengths, the pill's glide, the band's preview, retarget and order, the zoom, the keyboard and reduced motion.
4. Look at the page on Desktop, wide and at phone width.
5. ARCHITECTURE section 5, and any friction found to the backlog.

## Open questions

None.
