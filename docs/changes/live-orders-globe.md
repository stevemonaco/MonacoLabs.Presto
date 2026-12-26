# Live orders page

## Why

The best-known data animation on the web is a globe with orders arcing across it. [Shopify](https://shopify.engineering/2025-bfcm-live-globe) draws one arc per real order each Black Friday, and [Stripe](https://stripe.com/blog/globe) and [GitHub](https://github.blog/engineering/engineering-principles/how-we-built-the-github-globe/) put one on their home pages. The gallery has nothing on that scale: Dashboard swaps canned datasets every 800 ms, and no page shows what to do when events arrive faster than they can be animated. That is the hard part. Shopify stopped drawing an arc for every order because it became "[a visual mess](https://shopify.engineering/bfcm-3d-data-visualization)" and slowed the frame rate.

It also tests the library where it is least proven: a dense 3D scene on the render thread, fed from the UI thread, under live controls.

Depends on `CompositorScene.FillDots` and `StrokeLines` ([BRIDGE-SCENES](../specs/avalonia-bridge/compositor-scenes.md), [BRIDGE-BACKENDS](../specs/avalonia-bridge/render-backends.md)).

## What

A Demo page, `--page live-orders`. A dotted globe turns slowly under a counter, a rate chart and a feed of recent orders. All data is invented and seeded.

- **Globe.** Land is a field of dots, spaced evenly by a sunflower spiral and kept where a small land mask says so. Dots shrink and dim towards the limb, and a soft halo sits behind.
- **Orders.** An order draws an arc from shop to buyer. It rises higher the farther it goes, its head runs ahead of a tapering tail, and it lands with a ring that spreads and fades. An arc behind the globe is hidden by it.
- **Shipments.** A second layer, switched on its own: a parcel leaves a fulfillment center on a lower, slower path, and the center pulses as it goes. Orders are quick and bright, shipments slow and steady.
- **Bursts.** A Rate slider runs from 1 to 2 000 orders a second. Up to a budget every order gets an arc; past it, the rest light a glint at their destination, and the counter still counts every one. A Flash sale button sends a spike from one city.
- **Turning.** Drag to turn, and let go to let it coast. Left alone for a few seconds it goes back to its slow spin.
- **Flying to a place.** Choosing an order in the feed, or a city, turns the globe there along the shortest way, zooms in a little and opens a card pinned to the spot.
- **Opening.** The dots arrive in a wave from one pole, the halo comes up, and the first arcs go out.

Under reduced motion the globe does not spin, choosing a place cuts to it, and an order is a glint with no arc. The counter still updates.

## Decisions

- **It is a sample, with no 3D type in the library.** Reason: the non-goal on 3D scene adapters stands, as it did for Cube (ARCHITECTURE section 5). A sphere needs less than Cube does: no perspective matrix, and a point is hidden when it is behind the center plane and inside the disc. Rejected: a reusable `Globe` control before anything but this page wants one.
- **One scene draws the globe, its arcs and its rings.** Reason: they share a turn and hide each other. The feed, counter and card stay ordinary controls. Rejected: `ParticleScene` for the arcs, whose projectiles know nothing of a sphere.
- **An order is a struct in a fixed pool, and its progress comes from the clock.** Reason: at 2 000 a second, an animation object each is the cost, not the drawing. Presto drives what is few and interruptible: the turn, the zoom, the opening and the pulses. The page says which is which.
- **Orders cross to the scene once a frame, as one batch.** Reason: `Post` allocates per message (BRIDGE-SCENES).
- **Past the budget, detail goes before orders do.** Reason: the number has to stay honest while the picture stays readable. Rejected: a queue, which shows a rush minutes late; dropping orders silently.
- **The globe turns as a quaternion.** Reason: flying between two places takes the shortest way, and a drag works the same at the poles. Rejected: Cube's yaw and pitch, which must be clamped.
- **Quality steps down by itself, inside this page.** When frames run long for two seconds, the page halves the land dots, then the arc budget, and does not step back up. Shopify and GitHub both do this. Reason: the same page runs on a phone and in a browser. Rejected: a library quality governor now, with one user to design it from; if a second scene needs one, it becomes a proposal.
- **The land mask is a small bitmap generated from Natural Earth**, which is public domain, and committed with the script that made it. Rejected: tracing another site's globe.
- **No live network feed.** Reason: a gallery page must work offline and look the same in every test.

## Spec changes

None for the page: no spec owns sample code, and its decisions go to the Gallery list in ARCHITECTURE section 5. Any library problem it finds is fixed in that feature's spec or added to the backlog.

## Tasks

1. `GlobeGeometry`: the spiral, the mask lookup, latitude and longitude to a point, arcs with their height, and what is hidden. Unit tests for each, including an arc between opposite points and one across the 180° meridian.
2. `OrderStream`: seeded orders and shipments, the rate, and the budget. Unit tests: the same seed gives the same orders, and the counter equals the orders made at any rate.
3. `GlobeScene`: dots, halo, arcs, rings and glints. Tests: a posted batch draws, the pool never grows, and a warm frame stays within the scene allocation budget.
4. Drag, coast, idle spin and flying to a place. Tests: the shortest way is taken, and a drag during a flight takes over where the globe stands.
5. `LiveOrdersPage` with its feed, chart, card and nav entry. Page tests, reduced motion included.
6. Look at the page on Desktop at 1200×900 and at 360 DIPs wide, in both themes, at 1, 50 and 2 000 orders a second.
7. Measure frame times on Desktop (Release) and Browser at each rate. The target is 60 fps on both at 50 orders a second, with the step-down allowed on Browser.
8. ARCHITECTURE section 5, and what was found to the backlog.

## Open questions

- How many dots can each head afford? GitHub draws about 12 000 for the whole globe and drops to about 8 000 when slow. Measured on a desktop machine ([BRIDGE-BACKENDS](../specs/avalonia-bridge/render-backends.md) Decisions; the methods are in [BRIDGE-SCENES](../specs/avalonia-bridge/compositor-scenes.md)), 6 000 dots with 100 lines of 48 points take 3.9 to 5.2 ms a frame on Desktop and 4.6 to 5.1 ms on Browser (5.8 to 6.4 ms there when the GPU is waited for), nearly all of it the dots. Phones were not measured, and the starting number is still to be chosen.
- Should the camera have perspective? Proposed: no. A flat projection is simpler and close to how these globes look from far away. Decide on screen in task 3.
