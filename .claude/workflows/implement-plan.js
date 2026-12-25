export const meta = {
  name: 'implement-plan',
  description: 'Implement a change item by item (specs updated with the code, up to three independent items at once, an early review only for items later ones build on), then one parallel review of everything, one fix pass, a full test run with fix rounds, and close the change',
  whenToUse: 'The implementation phase once a change is agreed. args: a change proposal path (docs/changes/<name>.md), a docs/BACKLOG.md item, or the plan text; or { plan, maxParallel: 3, reviewEach: false, maxTestRounds: 3, priorWork }',
  phases: [
    { title: 'Decompose', detail: 'read the plan and split it into ordered work items' },
    { title: 'Implement', detail: 'independent items at once in worktrees, merged before the next; foundation items are reviewed and tightened as they land' },
    { title: 'Review', detail: 'in parallel: concision per item and across items, plan coverage; then one fix' },
    { title: 'Test', detail: 'build + full test run, fix rounds until green' },
    { title: 'Report', detail: 'when green, delete the change file and its backlog lines' },
  ],
}

const opts = typeof args === 'string' ? { plan: args } : (args ?? {})
if (!opts.plan) throw new Error('args must be the change: a docs/changes/<name>.md path, a docs/BACKLOG.md item, or plan text — or { plan, maxParallel, reviewEach, maxTestRounds, priorWork }')
const maxParallel = opts.maxParallel ?? 3
const reviewEach = opts.reviewEach ?? false
const maxTestRounds = opts.maxTestRounds ?? 3
const priorWork = opts.priorWork
  ? `

EARLIER WORK IN THIS RUN: the working tree also holds uncommitted changes from these earlier plans. They are not part of this plan: build on them, but do not review, revert or report gaps in them unless this plan's own edits broke them.
${opts.priorWork}`
  : ''

// ---------------------------------------------------------------- schemas

const STRINGS = { type: 'array', items: { type: 'string' } }

const PLAN_SCHEMA = {
  type: 'object',
  properties: {
    title: { type: 'string' },
    source: { type: 'string', description: 'Where the plan was read from: the change file path, "docs/BACKLOG.md", or "inline"' },
    changeFile: { type: 'string', description: 'The docs/changes/<name>.md path when the plan is a change proposal, else ""' },
    backlogItems: { type: 'array', items: { type: 'string' }, description: 'The exact docs/BACKLOG.md lines this plan resolves, copied verbatim; empty when none' },
    summary: { type: 'string', description: '3-6 sentences another agent can use as context for the whole plan' },
    items: {
      type: 'array',
      items: {
        type: 'object',
        properties: {
          id: { type: 'string', description: 'short slug, e.g. "clock"' },
          title: { type: 'string' },
          area: { type: 'string', enum: ['core', 'bridge', 'sample', 'tests', 'docs'] },
          brief: { type: 'string', description: 'Self-contained instructions: what to build, existing files it extends, upstream files to read when it touches a ported module, acceptance criteria' },
          files: { type: 'array', items: { type: 'string' }, description: 'Repo-relative paths of every file the item creates or edits, its specs and tests included' },
          dependsOn: { type: 'array', items: { type: 'string' }, description: 'Ids of the earlier items whose code, specs or markup this one needs; empty when it could be built first' },
          upstream: { type: 'array', items: { type: 'string' }, description: 'Optional provenance: anime.js 4.5.0 files to read when the item touches a ported module, e.g. src/timer/timer.js, tests/suites/timings.test.js' },
          visual: { type: 'boolean', description: 'true only when the result must be seen in the Desktop sample' },
          foundation: { type: 'boolean', description: 'true only when later items call or copy what this one introduces, so a mistake in it would spread' },
        },
        required: ['id', 'title', 'area', 'brief', 'files', 'dependsOn', 'upstream', 'visual', 'foundation'],
      },
    },
  },
  required: ['title', 'source', 'changeFile', 'backlogItems', 'summary', 'items'],
}

const IMPLEMENT_SCHEMA = {
  type: 'object',
  properties: {
    summary: { type: 'string', description: '1-3 sentences: what now exists' },
    filesCreated: STRINGS,
    filesModified: STRINGS,
    testsAdded: STRINGS,
    testsPassed: { type: 'boolean' },
    verified: { type: 'string', description: 'Which tests ran and their result; for visual items, what you observed in the sample' },
    blockers: { type: 'array', items: { type: 'string' }, description: 'Parts of the item not done and why; empty when complete' },
  },
  required: ['summary', 'filesCreated', 'filesModified', 'testsAdded', 'testsPassed', 'verified', 'blockers'],
}

const ISOLATED_SCHEMA = {
  ...IMPLEMENT_SCHEMA,
  properties: {
    ...IMPLEMENT_SCHEMA.properties,
    worktree: { type: 'string', description: 'The path `tree.ps1 save` printed' },
    commit: { type: 'string', description: 'The full commit id `tree.ps1 save` printed' },
  },
  required: [...IMPLEMENT_SCHEMA.required, 'worktree', 'commit'],
}

const MERGE_SCHEMA = {
  type: 'object',
  properties: {
    conflicts: { type: 'array', items: { type: 'string' }, description: 'Each conflicting file and how it was resolved' },
    buildOk: { type: 'boolean' },
    testsOk: { type: 'boolean' },
    problems: { type: 'array', items: { type: 'string' }, description: 'What the merge broke and is still broken, which stops the run; empty when it is clean' },
    notes: { type: 'array', items: { type: 'string' }, description: 'Anything else worth telling, such as stale text a later item owns' },
    keptWorktrees: { type: 'array', items: { type: 'string' }, description: 'Worktrees `tree.ps1 remove` reported as kept, with its reason' },
  },
  required: ['conflicts', 'buildOk', 'testsOk', 'problems', 'notes', 'keptWorktrees'],
}

const FINDINGS_SCHEMA = {
  type: 'object',
  properties: {
    findings: {
      type: 'array',
      items: {
        type: 'object',
        properties: {
          file: { type: 'string' },
          line: { type: 'integer' },
          summary: { type: 'string' },
          fix: { type: 'string', description: 'The concrete change to make' },
          confidence: { type: 'string', enum: ['high', 'medium', 'low'] },
        },
        required: ['file', 'summary', 'fix', 'confidence'],
      },
    },
  },
  required: ['findings'],
}

const FIX_SCHEMA = {
  type: 'object',
  properties: {
    applied: STRINGS,
    skipped: {
      type: 'array',
      items: {
        type: 'object',
        properties: { finding: { type: 'string' }, reason: { type: 'string' } },
        required: ['finding', 'reason'],
      },
    },
    buildOk: { type: 'boolean' },
    testsOk: { type: 'boolean' },
  },
  required: ['applied', 'skipped', 'buildOk', 'testsOk'],
}

const TEST_SCHEMA = {
  type: 'object',
  properties: {
    buildOk: { type: 'boolean' },
    buildErrors: STRINGS,
    warnings: STRINGS,
    passed: { type: 'integer' },
    failed: { type: 'integer' },
    skipped: { type: 'integer' },
    failures: {
      type: 'array',
      items: {
        type: 'object',
        properties: { test: { type: 'string' }, message: { type: 'string' } },
        required: ['test', 'message'],
      },
    },
    changedFiles: STRINGS,
  },
  required: ['buildOk', 'buildErrors', 'warnings', 'passed', 'failed', 'skipped', 'failures', 'changedFiles'],
}

// ---------------------------------------------------------------- prompts

const EDIT_RULES = `

Rules: you are the only agent editing this working tree, so never run two builds at once. Use PowerShell. Do not commit, stash, checkout, reset or otherwise change git state — the user reviews and commits. Never send real OS mouse or keyboard input (only the avalonia_devtools tools may drive a Presto app), take every screenshot with its \`screenshot\` tool, never with a script or an OS capture, and never inspect another application's window. When touching a ported module or its ported tests, read the anime.js 4.5.0 source first as provenance (the specs, not upstream, decide behavior): a local checkout if one exists, otherwise fetch the files from github.com/juliangarnier/anime at tag v4.5.0 with WebFetch. Keep the libraries and samples trim- and NativeAOT-clean (CLAUDE.md, Code conventions; CORE-TARGETS; ARCHITECTURE §3-4): no new reflection, no string-path \`Binding\`/\`ReflectionBinding\`, no \`MakeGenericType\`, \`Type.GetType\`/\`Assembly.GetType\` or reflection-based JSON; a library type animated by name implements \`IMemberTarget\`, Avalonia internals are reached with \`[UnsafeAccessor]\`, a sample's plain-object target calls \`Presto.RegisterTarget<T>()\`, and nothing adds IL2xxx/IL3xxx warnings or suppressions.`

const READ_ONLY_RULES = ` Do not edit files, build, or run tests.`

// Not `dotnet test --solution`, which stops at the Android heads to ask for a device when several are available.
const ALL_TESTS = ['MonacoLabs.Presto.Tests', 'MonacoLabs.Presto.Avalonia.Tests', 'PrestoGallery.Tests', 'Tempo.Tests']
  .map(project => `\`dotnet test --project tests/${project}\``).join(', ')

const AFFECTED_TESTS = `the affected test projects, once each, with \`dotnet test --project tests/<name>\`: MonacoLabs.Presto.Tests always (seconds; it holds SpecTests), MonacoLabs.Presto.Avalonia.Tests when the bridge or a spec changed (it holds SpecCoverageTests), PrestoGallery.Tests (90 s) only when the gallery changed, Tempo.Tests only when Tempo changed. Do not run the other suites: a full run of all four follows at the end of the plan`

const hotReload = isolated => `
Visual verification (this item changes what the sample shows):
- Load the avalonia_devtools tools with ToolSearch("+avalonia").
${isolated
    ? '- A PrestoGallery.Desktop process that is already running shows another tree, so leave it alone. Start your own from this worktree, and attach to that process: run'
    : '- If a PrestoGallery.Desktop process is already running, attach-to-app and reuse it: hot reload applies your edits to the live instance.\n- Otherwise run'} \`dotnet watch --project samples/PrestoGallery/PrestoGallery.Desktop\` in the background, wait for the window, then attach-to-app. .axaml edits are patched live; C# edits hot-reload through dotnet watch except rude edits (new types, changed signatures), which need the watch process restarted.
- Drive the page with input, then confirm end states with screenshot and props (CLAUDE.md, Screenshots). Record what you saw in \`verified\`.
- Send input only through the avalonia_devtools \`input\`, \`action\` and \`set-prop\` tools. Never use real OS input (SendInput, mouse_event, keybd_event, SetCursorPos, UI Automation, AutoHotkey, or anything else that moves the real cursor or types on the user's desktop). If DevTools cannot drive something (drags, wheel, multi-touch), say so in \`blockers\` and leave it for the user.
- Take every screenshot with the avalonia_devtools \`screenshot\` tool, on the window or any control in it. Never write a capture script (PrintWindow, CopyFromScreen, ffmpeg) or capture the screen, and never inspect or read other applications' windows. What the tool cannot show (Avalonia's diagnostic overlays, the title bar) goes in \`blockers\` for the user to look at.
- Stop any watch process you started before finishing.
`

const decomposePrompt = `You are decomposing an implementation plan for MonacoLabs.Presto into ordered work items that other agents will implement, each in a fresh context, up to ${maxParallel} at once when they do not depend on each other.

PLAN INPUT (verbatim from the user):
${opts.plan}

Resolve the input first:
- a docs/changes/<name>.md path → that change proposal (format in docs/changes/README.md); \`changeFile\` is its path;
- text matching lines of docs/BACKLOG.md → those backlog items, plus the specs their tags name;
- anything else → the input is the plan text itself.
Copy every docs/BACKLOG.md line the plan resolves into \`backlogItems\`, verbatim. Read docs/ARCHITECTURE.md in full either way for architecture and API conventions, then the feature specs in docs/specs/ (format in docs/specs/README.md; find them through each folder's index.md) for every feature the plan touches, then the parts of the codebase the plan touches (existing types, tests, samples) so items refer to what actually exists. Each \`brief\` names the spec files its item must update, or the draft spec it must create for a new feature.

Produce 3–6 work items in dependency order, more only when the plan cannot fit. Every item costs a fresh agent that rereads the specs and code, so group work that shares files or context (a feature with its markup, its docs and its AOT probe case; sample pages of one kind) and split only where one agent could not finish in one sitting or where parts can be built at the same time, such as a gallery page and Tempo once the library work they use is in. Items run at the same time in separate worktrees and are merged afterwards, so \`dependsOn\` and \`files\` decide the order: name in \`dependsOn\` every earlier item whose result an item needs, and when unsure name it, but do not chain items that merely follow each other in the plan. Two items that edit the same source, test or spec file never run together (a spec's requirement ids would collide), so give each file one owner where you can. Each \`brief\` is self-contained — what to build, which existing files it extends or must stay consistent with, which upstream anime.js 4.5.0 files (src/...) and test suites (tests/suites/...) to read when it touches a ported module, and concrete acceptance criteria. Tests belong inside the item that implements the behavior. Mark \`visual: true\` only when the result must be seen in the Desktop sample (bridge/sample work); core work is verified by tests. Mark \`foundation: true\` only when later items call or copy what the item introduces: those are reviewed before the next item starts, everything else at the end.${READ_ONLY_RULES}`

const isolationRules = `

YOU WORK IN YOUR OWN GIT WORKTREE, while other items are built in theirs:
- Before anything else run \`pwsh -NoProfile -Command '& "$(git rev-parse --path-format=absolute --git-common-dir)/../.claude/workflows/tree.ps1" sync'\` from the worktree's root: the main tree's copy of the script, since the worktree may start from an older commit without it. It brings in the earlier items' uncommitted work and prints the worktree's path and the main tree's. If it fails, stop and say so in \`blockers\`.
- Read and edit files only under the worktree's path. The main tree belongs to the user; only its git-ignored reference files (tools/anime) may be read there.
- Other agents build and test at the same time. Pass \`-m:8 -nodeReuse:false\` to every \`dotnet build\`, and test with \`dotnet test --project tests/<name> --no-build\` after building that project (\`dotnet test\` hands those switches to the test app, which rejects them). Where these instructions say to build the solution, build only the test projects and heads your item touches: the solution is built after the merge. A test that fails on timing or allocation gets one rerun on its own before you treat it as broken.
- Report repo-relative file paths.
- When everything is done, stop every process you started here, then run \`pwsh -NoProfile -File .claude/workflows/tree.ps1 save\` and return the path and commit it prints. Edits made after it are lost.`

function implementPrompt(plan, item, done, remaining, beside) {
  const doneText = done.length
    ? done.map(d => `- ${d.item.id} ${d.item.title}: ${d.result.summary} (files: ${d.result.filesCreated.concat(d.result.filesModified).join(', ') || 'none'})`).join('\n')
    : '- nothing yet, this is the first item'
  const remainingText = remaining.length ? remaining.map(r => `- ${r.id} ${r.title}`).join('\n') : '- none'
  return `You are implementing one work item of a plan for MonacoLabs.Presto. A reviewer reads your diff later and flags anything that could be smaller, so build exactly what the item asks for and nothing speculative.

PLAN: ${plan.title}
${plan.summary}

ALREADY IMPLEMENTED by earlier items (build on it, do not redo it):
${doneText}

LATER ITEMS (do not start them, but do not paint them into a corner):
${remainingText}

${beside.length ? `BEING BUILT RIGHT NOW by other agents, merged with yours afterwards (leave their files alone; in files both must add to, such as CHANGELOG.md, only add lines):
${beside.map(b => `- ${b.id} ${b.title} (files: ${b.files.join(', ')})`).join('\n')}

` : ''}YOUR ITEM: ${item.id} — ${item.title} [${item.area}]
${item.brief}
Files likely involved: ${item.files.join(', ') || 'see brief'}
Upstream provenance to read first: ${item.upstream.join(', ') || 'see brief'}

How to work:
1. Read the feature's spec in docs/specs/ and the existing code you are extending before writing anything.
2. Implement only this item, minimally: no abstractions with one implementation, no options nothing uses, no helper types for one call site, no comments that restate code. Match the surrounding style.
3. \`dotnet build MonacoLabs.Presto.slnx\` must succeed with no new warnings.
4. Port/write the tests the brief names. While working, run only the classes you are changing (\`dotnet test --project tests/<name> --filter-class '*SomeTests'\`). When the item is done, run ${AFFECTED_TESTS}. They must pass. If the item has no testable behavior, say so in \`verified\`.
5. Update the spec in the same item (docs/specs/README.md has the format): add or change requirements for the behavior you changed, cite the tests that pin them, strike requirements that no longer hold, add new public types to its \`types\`, and record each design decision the item made in the spec's Decisions section with its reason. Mark a requirement \`(inherited)\` when it records a choice nobody asked for. \`SpecTests\` and \`SpecCoverageTests\` must pass.
6. If part of the item is impossible or conflicts with what exists, do the rest and list the gap in \`blockers\` — never silently narrow it.
${item.visual ? hotReload(beside.length > 0) : ''}${priorWork}${EDIT_RULES}${beside.length ? isolationRules : ''}`
}

function mergePrompt(plan, built) {
  return `Bring ${built.length} items of the plan "${plan.title}" into the MonacoLabs.Presto working tree. Each was built on its own in a git worktree and saved as a commit no branch points at.

${built.map(b => `- ${b.item.id} ${b.item.title}: ${b.result.summary}`).join('\n')}

1. From the repository root run \`pwsh -NoProfile -File .claude/workflows/tree.ps1 merge ${built.map(b => b.result.commit).join(' ')}\`. It writes the changes into the working tree without committing.
2. Each \`conflict:\` line names a file with conflict markers. Resolve them so that both items' work survives, reading \`git show <commit> -- <file>\` for what each one meant. Where two items gave one new spec requirement the same id, renumber the later one and its citations.
3. \`dotnet build MonacoLabs.Presto.slnx\` must succeed, and so must \`dotnet test --project tests/MonacoLabs.Presto.Tests\` and \`dotnet test --project tests/MonacoLabs.Presto.Avalonia.Tests --filter-class '*SpecCoverageTests'\`, plus the test classes that cover any file you resolved by hand. The other suites run later. Fix only what the merge broke; what of it stays broken goes in \`problems\`, anything else in \`notes\`.
4. When all of it is in, run \`pwsh -NoProfile -File .claude/workflows/tree.ps1 remove ${built.map(b => `'${b.result.commit}=${b.result.worktree}'`).join(' ')}\`. It keeps a worktree that holds anything the commit lacks; report those and leave them.${priorWork}${EDIT_RULES}`
}

function concisionPrompt(scope, purpose) {
  return `You are a read-only reviewer with one job: make this change smaller without losing required behavior.${READ_ONLY_RULES}

CHANGE UNDER REVIEW: ${scope}
WHAT IT WAS MEANT TO DO:
${purpose}

Sprawl to look for:
- abstractions with one implementation or call site: interfaces, base classes, generics, delegates, options or parameters nothing needs
- new files or types that belong in an existing one; helpers duplicating something already in the repo or the BCL
- speculative features, public surface the plan did not ask for, dead or unused members, guards against impossible states
- comments that restate code, label sections, narrate steps or address the reviewer; XML docs on private members (the CLAUDE.md comment rules)
- LINQ or allocations in tick/render hot paths (the tick path uses intrusive linked lists)
- tests that duplicate each other or test the language instead of behavior
- trim/AOT hazards: new reflection, string-path or reflection bindings, \`MakeGenericType\`, \`GetType(string)\`, reflection JSON, a library type animated by name without an \`IMemberTarget\` table, Avalonia internals reached other than through \`[UnsafeAccessor]\`, or a new IL2xxx/IL3xxx suppression (fix = the AOT-safe equivalent)
Do NOT flag: ported structure that the regression tests ported from upstream pin, even when it looks redundant, naming or formatting taste, or missing functionality.

Report only findings a maintainer would act on, each with a concrete \`fix\` that deletes or merges something. confidence: high = certain it is removable, medium = probably, low = a suggestion. Fewer, sharper findings beat a long list.${priorWork}`
}

function coveragePrompt(plan, done) {
  const reported = done.map(d => `- ${d.item.id} ${d.item.title}: ${d.result.summary}${d.result.blockers.length ? ` — BLOCKERS: ${d.result.blockers.join('; ')}` : ''}`).join('\n')
  return `You are a read-only reviewer checking that the working-tree changes actually implement the plan.${READ_ONLY_RULES}

PLAN: ${plan.title} (source: ${plan.source})
${plan.summary}

What each implementer reported:
${reported}

Read the plan source and the change (\`git status --porcelain\`, \`git diff\`, and every untracked file in full). For every requirement in the plan confirm it is implemented and has a test where the plan or its spec calls for one; a ported upstream test counts only for behavior it already pins. Then confirm the specs in docs/specs/ match the change: every changed behavior is reflected in its spec's requirements with the tests that pin it, and nothing in a touched spec now contradicts the code; a change that diverges from its spec without updating it is a gap. Report each gap as a finding: file = where it should live, summary = what is missing, fix = the smallest change that closes it. Ignore style and concision — another reviewer covers those. confidence: high = the plan explicitly requires it and it is absent, medium = implied by the plan, low = nice to have.${priorWork}`
}

function tightenPrompt(findings, context) {
  const list = findings.map((f, i) => `${i + 1}. ${f.file}${f.line ? ':' + f.line : ''} — ${f.summary}\n   Fix: ${f.fix}`).join('\n')
  return `Apply these review findings to the MonacoLabs.Presto working tree.${context}

${list}

Apply each one unless it would remove behavior the plan requires or break a test; then skip it and say why. Make no unrelated changes. Several reviewers worked independently, so treat findings that overlap as one. When done, \`dotnet build MonacoLabs.Presto.slnx\` must pass, and so must ${AFFECTED_TESTS}. If a fix breaks them and cannot be repaired within the finding's scope, undo that fix and mark it skipped.${EDIT_RULES}`
}

const TEST_PROMPT = `Run the full verification for MonacoLabs.Presto and report the results exactly as observed. Do not edit files.
1. \`dotnet build MonacoLabs.Presto.slnx\` — record every error and every warning.
2. Each of ${ALL_TESTS}, one after another, even when an earlier one fails — record the passed/failed/skipped counts summed over the four and, for each failure, the test name and its assertion message.
3. \`git status --porcelain\` — record the changed files.
If the build fails, skip step 2 but still do step 3.${priorWork}`

function testFixPrompt(tests, plan) {
  const problems = tests.buildOk
    ? tests.failures.map(f => `- ${f.test}: ${f.message}`).join('\n')
    : tests.buildErrors.map(e => `- ${e}`).join('\n')
  return `The MonacoLabs.Presto build/test run is red after implementing "${plan.title}". Make it green with the smallest correct change.

${tests.buildOk ? 'Failing tests' : 'Build errors'}:
${problems}

For each failure decide whether the implementation or the test is wrong by checking the plan and the specs (upstream anime.js only for behavior a ported test pins), then fix that side. Never delete, skip or loosen a test to make it pass unless it asserts something the plan or a spec contradicts, and say so in \`skipped\` if you do. Finish with \`dotnet build MonacoLabs.Presto.slnx\` green, the tests above passing, and the suites they belong to green; a full run of all four suites follows.${priorWork}${EDIT_RULES}`
}

function closePrompt(plan) {
  const steps = []
  if (plan.changeFile) steps.push(`Delete ${plan.changeFile}: its decisions must already be in the specs' Decisions sections. If one is not, move it there first, with its reason.`)
  if (plan.backlogItems.length) steps.push(`Remove these lines from docs/BACKLOG.md:\n${plan.backlogItems.map(l => `  ${l}`).join('\n')}`)
  return `All tests pass after implementing "${plan.title}". Close it:\n${steps.map((s, i) => `${i + 1}. ${s}`).join('\n')}\nChange nothing else.${EDIT_RULES}`
}

function actionable(review, label) {
  const all = review?.findings ?? []
  const kept = all.filter(f => f.confidence !== 'low')
  if (all.length !== kept.length) log(`${label}: ${all.length - kept.length} low-confidence finding(s) not applied`)
  return kept
}

// Files several items add lines to, which the merge settles.
const SHARED_FILES = /(^|\/)(CHANGELOG\.md|GUIDE\.md|BACKLOG\.md|PublicAPI\.Unshipped\.txt|docs\/specs\/([^/]+\/)?index\.md|MonacoLabs\.Presto\.AotProbe\/(ProbeCases|Program)\.cs)$/i

const slashed = file => file.replaceAll('\\', '/')
const ownFiles = item => new Set(item.files.map(f => slashed(f).toLowerCase()).filter(f => !SHARED_FILES.test(f)))

/** The next items to build together: their dependencies are in, no two own a file, and one at most drives the sample. */
function nextWave(remaining, finished) {
  const pending = new Set(remaining.map(i => i.id))
  const wave = []
  for (const item of remaining) {
    if (wave.length === maxParallel) break
    if (item.dependsOn.some(id => id !== item.id && pending.has(id) && !finished.has(id))) continue
    if (item.visual && wave.some(w => w.visual)) continue
    const files = ownFiles(item)
    if (wave.some(w => [...ownFiles(w)].some(f => files.has(f)))) continue
    wave.push(item)
  }
  return wave.length ? wave : remaining.slice(0, 1)
}

function relative(result) {
  const root = slashed(result.worktree).replace(/\/?$/, '/')
  const strip = file => slashed(file).toLowerCase().startsWith(root.toLowerCase()) ? slashed(file).slice(root.length) : file
  return { ...result, filesCreated: result.filesCreated.map(strip), filesModified: result.filesModified.map(strip) }
}

const changedFiles = result => result.filesCreated.concat(result.filesModified)

function itemScope(result) {
  return `these files: ${changedFiles(result).join(', ')} (read created files in full; for modified ones use \`git diff -- <file>\`)`
}

// ---------------------------------------------------------------- run

phase('Decompose')
const plan = await agent(decomposePrompt, { label: 'decompose', phase: 'Decompose', schema: PLAN_SCHEMA })
if (!plan) throw new Error('Decomposition did not complete; nothing was changed.')
log(`${plan.title}: ${plan.items.length} item(s) from ${plan.source} — up to ${maxParallel} at once, ${plan.items.filter(i => reviewEach || i.foundation).length} reviewed as they land`)

phase('Implement')
const done = []
const tightened = []
const unmerged = []
const reviewed = new Set()
let remaining = plan.items
let stoppedAt = null
while (remaining.length && !stoppedAt) {
  const wave = nextWave(remaining, new Set(done.map(d => d.item.id)))
  remaining = remaining.filter(i => !wave.includes(i))
  log(`[${plan.items.length - remaining.length}/${plan.items.length}] ${wave.map(i => `${i.id} — ${i.title}`).join(' | ')}`)

  const isolated = wave.length > 1
  const results = await parallel(wave.map(item => () => agent(
    implementPrompt(plan, item, done, remaining, wave.filter(i => i !== item)),
    { label: `implement:${item.id}`, phase: 'Implement', ...(isolated ? { schema: ISOLATED_SCHEMA, isolation: 'worktree' } : { schema: IMPLEMENT_SCHEMA }) })))
  const landed = wave.map((item, i) => ({ item, result: results[i] && isolated ? relative(results[i]) : results[i] })).filter(d => d.result)
  const lost = wave.filter((_, i) => !results[i]).map(i => i.id)
  if (lost.length) {
    stoppedAt = lost.join(', ')
    log(`${stoppedAt} did not complete${isolated ? ' (its worktree may be left under .claude/worktrees)' : ''}; later items may depend on it, so stopping implementation and reviewing what exists`)
  }

  if (isolated && landed.length) {
    const ids = landed.map(d => d.item.id).join('+')
    const merge = await agent(mergePrompt(plan, landed), { label: `merge:${ids}`, phase: 'Implement', schema: MERGE_SCHEMA })
    if (!merge) {
      unmerged.push(...landed.map(d => ({ item: d.item.id, commit: d.result.commit, worktree: d.result.worktree })))
      stoppedAt = `merge of ${ids}`
      log(`${stoppedAt} did not complete; each item's work is in its commit: ${unmerged.map(u => `${u.item} ${u.commit}`).join(', ')}`)
      break
    }
    if (merge.conflicts.length) log(`merge conflicts resolved: ${merge.conflicts.join('; ')}`)
    if (merge.notes.length) log(`merge notes: ${merge.notes.join('; ')}`)
    if (merge.keptWorktrees.length) log(`worktrees kept: ${merge.keptWorktrees.join('; ')}`)
    if (!merge.buildOk || !merge.testsOk || merge.problems.length) {
      stoppedAt ??= `merge of ${ids}`
      log(`merge of ${ids} is not clean: ${merge.problems.join('; ') || 'build or tests red'}`)
    }
  }
  done.push(...landed)
  for (const { item, result } of landed) if (result.blockers.length) log(`${item.id} blockers: ${result.blockers.join('; ')}`)

  const early = landed.filter(d => (reviewEach || d.item.foundation) && changedFiles(d.result).length)
  const earlyReviews = await parallel(early.map(d => () => agent(concisionPrompt(itemScope(d.result), d.item.brief), { label: `review:${d.item.id}`, phase: 'Implement', schema: FINDINGS_SCHEMA })))
  early.forEach((d, i) => { if (earlyReviews[i]) reviewed.add(d.item.id) })
  const findings = earlyReviews.flatMap((review, i) => actionable(review, early[i].item.id))
  if (!findings.length) continue
  const ids = early.map(d => d.item.id).join('+')
  const fix = await agent(tightenPrompt(findings, ` They concern ${early.map(d => `"${d.item.title}"`).join(' and ')} of plan "${plan.title}".`), { label: `tighten:${ids}`, phase: 'Implement', schema: FIX_SCHEMA })
  tightened.push({ item: ids, findings: findings.length, applied: fix?.applied ?? [], skipped: fix?.skipped ?? [] })
}

if (!done.length) {
  return { plan: { title: plan.title, source: plan.source }, implemented: [], stoppedAt, unmerged, note: 'Nothing landed in the working tree; nothing to review or test.' }
}

phase('Review')
const wholeTree = 'the whole working tree: `git status --porcelain`, `git diff`, and every untracked file read in full'
const unreviewed = done.filter(d => !reviewed.has(d.item.id) && changedFiles(d.result).length)
const reviews = await parallel([
  () => agent(concisionPrompt(wholeTree, `${plan.title}\n${plan.summary}\nOther reviewers cover each item on its own. This pass looks across items only: duplication between files written by different items, helpers that could be merged, surface no item needed.`), { label: 'review:concision', phase: 'Review', schema: FINDINGS_SCHEMA }),
  () => agent(coveragePrompt(plan, done), { label: 'review:coverage', phase: 'Review', schema: FINDINGS_SCHEMA }),
  ...unreviewed.map(d => () => agent(concisionPrompt(`${itemScope(d.result)}. A file may also hold other items' changes; another reviewer covers those`, d.item.brief), { label: `review:${d.item.id}`, phase: 'Review', schema: FINDINGS_SCHEMA })),
])
const reviewLabels = ['concision', 'coverage', ...unreviewed.map(d => d.item.id)]
const lostReviews = reviewLabels.filter((_, i) => !reviews[i])
if (lostReviews.length) log(`reviews that did not complete: ${lostReviews.join(', ')}`)
const finalFindings = reviews.flatMap((review, i) => actionable(review, reviewLabels[i]))
let finalFix = null
if (finalFindings.length) {
  finalFix = await agent(tightenPrompt(finalFindings, ` They come from the final reviews of plan "${plan.title}"; coverage gaps mean implementing the missing piece minimally.`), { label: 'fix:final', phase: 'Review', schema: FIX_SCHEMA })
}

phase('Test')
let tests = null
const testRounds = []
for (let round = 1; round <= maxTestRounds; round++) {
  tests = await agent(TEST_PROMPT, { label: `test:run-${round}`, phase: 'Test', schema: TEST_SCHEMA, effort: 'low' })
  if (!tests) break
  testRounds.push({ round, buildOk: tests.buildOk, passed: tests.passed, failed: tests.failed })
  if (tests.buildOk && tests.failed === 0) { log(`green: ${tests.passed} passed`); break }
  log(`round ${round}: ${tests.buildOk ? `${tests.failed} failing` : 'build failed'}`)
  if (round === maxTestRounds) { log(`still red after ${maxTestRounds} rounds; leaving it for the user`); break }
  await agent(testFixPrompt(tests, plan), { label: `test:fix-${round}`, phase: 'Test', schema: FIX_SCHEMA })
}
const green = !!tests && tests.buildOk && tests.failed === 0

phase('Report')
const blockers = done.flatMap(d => d.result.blockers.map(b => `${d.item.id}: ${b}`))
const unresolved = (finalFix?.skipped ?? []).map(s => `${s.finding}: ${s.reason}`)
let closed = 'nothing to close'
if (plan.changeFile || plan.backlogItems.length) {
  if (green && !stoppedAt && !blockers.length && !unresolved.length) {
    await agent(closePrompt(plan), { label: 'close', phase: 'Report', effort: 'low' })
    closed = [plan.changeFile && `deleted ${plan.changeFile}`, plan.backlogItems.length && `removed ${plan.backlogItems.length} backlog line(s)`].filter(Boolean).join('; ')
  } else {
    closed = `left open: ${!green ? 'tests not green' : stoppedAt ? 'implementation stopped' : 'open blockers or gaps'}`
  }
}

return {
  plan: { title: plan.title, source: plan.source, items: plan.items.length },
  implemented: done.map(d => ({ id: d.item.id, title: d.item.title, summary: d.result.summary, files: changedFiles(d.result), tests: d.result.testsAdded, verified: d.result.verified })),
  stoppedAt,
  unmerged,
  blockers,
  tightened,
  finalReview: { findings: finalFindings.length, applied: finalFix?.applied ?? [], unresolved, lostReviews },
  tests: tests ? { buildOk: tests.buildOk, passed: tests.passed, failed: tests.failed, failures: tests.failures, warnings: tests.warnings, rounds: testRounds } : 'not run',
  green,
  changedFiles: tests?.changedFiles ?? [],
  closed,
}
