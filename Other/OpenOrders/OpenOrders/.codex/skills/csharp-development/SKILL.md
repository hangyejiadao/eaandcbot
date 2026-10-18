---
name: csharp-development
description: Apply this repository's C# coding standards when creating, editing, reviewing, or refactoring C# and Razor code.
---

# Repository C# development standards

Apply these rules to every changed C# declaration and every new C# file in this repository.

## Required source layout

- Put one C# statement on each physical source line. Do not combine statements after a semicolon or place multiple statements inside a one-line method body.
- Put opening and closing braces on their own lines for classes, methods, properties with bodies, conditionals, loops, and `try`/`catch` blocks.
- Keep long expressions readable by wrapping them at argument or operator boundaries. Do not use formatting to hide multiple statements on one line.
- Preserve the existing namespace, target framework, dependency injection lifetime, and public behavior unless the task explicitly changes them.

## Documentation

- Add XML documentation to every class, record, struct, enum, interface, delegate, field, property, constructor, and method that is created or modified.
- Add a meaningful `<summary>` that describes behavior, side effects, units, defaults, or lifecycle. Do not use empty comments or comments that only repeat the member name.
- Add `<param>` for every method, constructor, and delegate parameter.
- Add `<returns>` for every non-void method, including `Task` and `Task<T>` methods.
- Add `<typeparam>` for generic declarations and `<exception>` when callers should reasonably handle a documented exception.
- Use `<inheritdoc/>` only when inherited documentation fully describes the member.
- Keep XML tags valid and balanced. Use UTF-8 source files so comments and user-facing text do not become garbled.

## Async and await

- An asynchronous method must use the `async` modifier and contain a real `await` of the asynchronous operation it exposes. Keep `async` and `await` together in the same implementation.
- Return `Task` or `Task<T>` from asynchronous methods. Do not use `async void` except for an event-handler signature that requires it.
- Propagate the caller's `CancellationToken` through I/O APIs when one is available.
- Do not wrap synchronous work in `Task.Run` merely to make a method appear asynchronous.
- If an operation is already represented by a task and no work follows it, return the task directly and remove the unnecessary `async` modifier.

## Nullability and safety

- Keep nullable reference types enabled and express optional values with `?`.
- Initialize non-nullable properties and fields, or make them nullable when construction and model binding can legitimately leave them unset.
- Validate external input at the application boundary.
- Never log passwords, tokens, secrets, or full request bodies.
- Keep Razor Page handlers thin and move reusable business or persistence logic into services when the change is larger than a local fix.

## Verification

- Run the narrowest useful `dotnet build` or test command after changes.
- Treat compiler errors, XML documentation errors, malformed Razor directives, and new nullable warnings in changed code as failures to fix.
- Review the diff for accidental encoding changes, one-line multi-statement code, missing XML documentation, and unrelated edits before finishing.

