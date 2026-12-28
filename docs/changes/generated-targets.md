# Generate the accessors of plain animated objects

## Why

Presto animates any object by the names of its properties. For an app's own types it builds the accessors as expression trees. With the JIT these compile to fast code. Under NativeAOT they are interpreted: correct, but slower and possibly allocating on every frame (CORE-TARGETS, edge cases). The way out today is a hand-written `ITargetAdapter`.

The library's own types avoid this with a table of typed delegates behind the internal `IMemberTarget`. A generator can write the same table for an app's types.

It would also make `Presto.RegisterTarget<T>()` unnecessary for those types, and turn a misspelled property into an error that lists the valid names.

Backlog: "A source generator (`[PrestoTarget]`) for plain objects animated by name".

## What

```csharp
[PrestoTarget]
public partial class Ship
{
    public double X { get; set; }
    public PrestoColor Hull { get; set; }
}
```

The generator implements a public `IMemberTarget` on the type, with an accessor for every public property and field that Presto can read and write. The object is then animated as before, without reflection.

It ships inside the core package, so an app adds nothing. A type without the attribute works as it does today.

**Limits:**

- The type and every type around it must be `partial`. The generator reports an error otherwise.
- One generator does not see what another one writes. Properties that CommunityToolkit.Mvvm generates from `[ObservableProperty]` *fields* are invisible here; its *partial property* form is visible, since the property is declared in the app's own code. The generator warns when a marked type has such fields.

**What does not change:** adapters in `Presto.Adapters` still come first, and so do dictionaries.

## Decisions

**An interface on the type, not a registration from a module initializer.** Reason: resolving costs one type check, and trimming removes a type that is never used. Rejected: a module initializer that registers tables, which would also cover types an app cannot edit but keeps all of them alive. Those keep `RegisterTarget<T>()` or an adapter.

**`IMemberTarget` and one factory become public.** Generated code lives in the app's assembly, so it needs a public way to build an accessor from a typed getter and setter, which is `ObjectTargetAdapter.MemberAccessor.Of` today. The interface is documented as written by the generator. Rejected: generating whole `IPropertyAccessor` classes, which copies the rounding and codec rules into every app.

**A derived type without the attribute uses its base's table.** Its own members then are not found. The error says to add the attribute, and an analyzer warning says so at build time.

## Spec changes

- **CORE-TARGETS**: added, what the generator writes, which members it takes, inheritance, and each diagnostic. The decision "Under NativeAOT, plain objects keep interpreted expression trees" gains the generator as the answer for a type that needs more.
- **ARCHITECTURE**: the new project, and that the core package carries an analyzer.

## Tasks

1. **Measure first, and stop if it is not worth it.** In the AOT probe, animate 1,000 plain objects through expression trees and through a hand-written table, and record time and bytes per frame. If interpreting costs little next to the rest of a tick, record that in CORE-TARGETS and close this proposal.
2. **The public shape**: the interface and the factory, with their API lines. Tests with a hand-written table.
3. **The generator**, in a project of its own beside the core. Tests: properties, fields, inherited and nested types, generic types, each numeric type, colors, codec types, members it must skip, and each diagnostic.
4. **Packaging.** Pack the generator into the core package, and check it from a project that installs the packed package, on the lowest SDK the core supports.
5. **Use it** for the plain targets in the gallery's scenes, in place of their `RegisterTarget` calls. Add an AOT probe case that animates a generated target without allocating.
6. **Docs**: GUIDE's trimming section, `llms.txt`, CHANGELOG.

## Open questions

- Is it wanted before 1.0? It only adds API, so it can come in any 1.x release. Recommended: do task 1 now and decide the rest on its numbers.
