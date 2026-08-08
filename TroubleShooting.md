# Troubleshooting

Build and reference issues encountered when compiling **TOTS_ModdingTools** with the
`dotnet` CLI / MSBuild, and how to resolve them.

Most of these stem from one root cause: the mod targets `net48`, but the game
(**Tales of the Shire**) is a Unity/Mono application whose assemblies were compiled
against Unity's own **unstripped Mono corlib**, which lays out framework types
differently from Microsoft's .NET Framework reference assemblies. When MSBuild resolves
against the machine's reference assemblies instead of the game's, types mismatch.

---

## 1. `Deconstruct` errors on `foreach` over a `Dictionary` (CS0411 / CS8129 / CS8130)

### Symptom
```
ExportArticy.cs(92,44): error CS0411: The type arguments for method
  'TupleExtensions.Deconstruct<T1,T2>(...)' cannot be inferred from the usage.
ExportArticy.cs(92,44): error CS8129: No suitable 'Deconstruct' instance or extension
  method was found for type 'KeyValuePair<string, List<(string, ArticyLocalizationPackage)>>'.
ExportArticy.cs(92,23): error CS8130: Cannot infer the type of implicitly-typed
  deconstruction variable 'tableName'.
```

### Cause
The code deconstructed each dictionary entry directly:

```csharp
foreach (var (tableName, table) in stringTables)   // stringTables is a Dictionary<,>
```

Iterating a `Dictionary<TKey,TValue>` yields `KeyValuePair<TKey,TValue>`. On
**.NET Framework 4.8**, `KeyValuePair<,>` has **no `Deconstruct` method** — that was
only added in .NET Core 2.0 / netstandard 2.1. The compiler falls back to
`TupleExtensions.Deconstruct` (for `Tuple<>`), which doesn't match, and the failed type
inference cascades into the CS8130 errors.

> Note: a `(string, ArticyLocalizationPackage)` **ValueTuple** deconstruction *is*
> supported on net48 — so tuple deconstruction elsewhere is fine; only the
> `KeyValuePair` case fails.

### Fix
Access `.Key` / `.Value` explicitly instead of deconstructing:

```csharp
foreach (var tableEntry in stringTables)
{
    string tableName = tableEntry.Key;
    var table = tableEntry.Value;
    ...
}
```

---

## 2. `Queue<>` / `Stack<>` "defined in mscorlib, but could not be found" (CS7069)

### Symptom
```
TaleManager_Patches.cs(306,57): error CS7069: Reference to type 'Queue<>' claims it is
  defined in 'mscorlib', but it could not be found
```

### Cause
The game's `Assembly-CSharp.dll` references `Queue<T>` (and `Stack<T>`) as living in
**`mscorlib`** — correct for Unity's Mono corlib. But MSBuild resolves the compile-time
`mscorlib` to **Microsoft's net48 reference assembly**, where `Queue<T>`/`Stack<T>` live
in **`System.dll`** instead. csc therefore cannot satisfy the game's
`Queue<>`‑in‑`mscorlib` reference.

`List<T>` / `Dictionary<,>` never break because they are in `mscorlib` in *both*
layouts — only the collection types that moved (`Queue`, `Stack`) fail.

Diagnosis was confirmed by reading the assemblies' metadata:

| Assembly | Defines `Queue<T>` / `Stack<T>`? |
| --- | --- |
| Game `Assembly-CSharp` | references them as `mscorlib` v4.0.0.0 |
| Unity `unstripped_corlib/mscorlib.dll` | **Yes** (identity matches) |
| Microsoft net48 ref `mscorlib.dll` | No |
| Microsoft net48 ref `System.dll` | Yes |

### Fix
Compile against the game's own corlib instead of the machine's reference assemblies, by
redirecting the framework path in `TOTS_ModdingTools.csproj`:

```xml
<PropertyGroup>
  ...
  <FrameworkPathOverride>$(TOTSPath)/unstripped_corlib</FrameworkPathOverride>
  <DisableImplicitFrameworkReferences>false</DisableImplicitFrameworkReferences>
</PropertyGroup>
```

and **stop referencing** the Microsoft reference-assemblies package (comment it out):

```xml
<!-- <ItemGroup Condition="'$(TargetFramework.TrimEnd(`0123456789`))' == 'net'">
    <PackageReference Include="Microsoft.NETFramework.ReferenceAssemblies" Version="1.0.3" PrivateAssets="all" />
</ItemGroup> -->
```

`FrameworkPathOverride` makes **every** framework assembly (`mscorlib`, `System`,
`System.Core`, ...) resolve from `unstripped_corlib`, so the whole corlib is internally
consistent and matches the layout `Assembly-CSharp` was built against.

> If you instead want a minimal, local workaround without touching the build config, you
> can read the game field via reflection as a non-generic `System.Collections.ICollection`
> so the compiler never has to bind `Queue<PumpStep>`. The framework-path fix above is
> preferred because it addresses the root cause for the whole project.

---

## 3. `The type 'Object' ... 'netstandard, Version=2.1.0.0' is not referenced` (CS0012)

### Symptom
After applying the `FrameworkPathOverride` fix (issue #2), ~140 errors like:
```
error CS0012: The type 'Object' is defined in an assembly that is not referenced.
  You must add a reference to assembly 'netstandard, Version=2.1.0.0,
  Culture=neutral, PublicKeyToken=cc7b13ffcd2ddd51'.
```

### Cause
The game's Unity assemblies were built against **`netstandard 2.1.0.0`**. The
`net48` toolchain only ships a built-in **`netstandard 2.0`** shim, which does not
satisfy the 2.1 reference.

### Fix
Reference the game's own `netstandard.dll` (which is 2.1.0.0) explicitly:

```xml
<Reference Include="$(TOTSPath)/unstripped_corlib/netstandard.dll" private="false"/>
```

---

## 4. Ambiguous `ToArray` / LINQ methods (CS0121)

### Symptom
```
error CS0121: The call is ambiguous between the following methods or properties:
  'System.IO.MonoLinqHelper.ToArray<T>(IEnumerable<T>)' and
  'System.Linq.Enumerable.ToArray<TSource>(IEnumerable<TSource>)'
```

### Cause
The `mscorlib` reference had `Publicize="true"`. Publicizing `mscorlib` exposes
Mono-internal helper types such as **`System.IO.MonoLinqHelper`**, whose extension
methods (`ToArray`, etc.) then compete with `System.Linq.Enumerable` during overload
resolution. Nothing in the mod needs `mscorlib` internals, so publicizing it is both
unnecessary and harmful.

### Fix
Reference `mscorlib` **without** publicizing it:

```xml
<!-- was: Publicize="true" -->
<Reference Include="$(TOTSPath)/unstripped_corlib/mscorlib.dll" private="false"/>
```

Game assemblies you *do* need internals from (e.g. `Assembly-CSharp.dll`,
`UnityEngine*.dll`) keep `Publicize="true"`.

---

## Benign warnings (safe to ignore)

These appear on a successful build and do **not** need fixing:

- **CS0436** — the BepInEx publicizer's `IgnoresAccessChecksToAttribute` coexisting with
  MonoMod's copy. Standard for publicized BepInEx mods; the compiler uses the correct one.
- **MSB3106** — cosmetic strong-name lookup notes for game DLLs (e.g. `Sirenix.*`)
  referenced by full path. The references still resolve.
- **CS0618** — obsolete Unity APIs (e.g. `UnityWebRequest.isNetworkError`).
- **CS0168 / CS0169 / CS0219 / CS0414 / CS0649** — unused / unassigned locals and fields.

---

## Prerequisites / environment notes

- `TOTSPath` is defined in `Directory.Path.props` and must point at the game install
  (default: `C:\Program Files (x86)\Steam\steamapps\common\TOTS`).
- The fixes above depend on `$(TOTSPath)/unstripped_corlib/` existing and containing the
  game's Mono corlib (`mscorlib.dll`, `System.dll`, `netstandard.dll`, `UnityEngine*.dll`, ...).
- Build from the repo with:
  ```bash
  dotnet build TOTS_ModdingTools/TOTS_ModdingTools.csproj -c Debug
  ```
