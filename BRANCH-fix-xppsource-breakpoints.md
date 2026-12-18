# Support X++ virtual source breakpoints in Visual Studio

The debugger can receive an exact xppSource moniker from Visual Studio symbols without treating it as a Windows file path.

## How it works

The RPC contract carries an optional fully qualified fallback function. The tool tries the requested source line first and only attempts method entry when Visual Studio rejects the virtual location and the caller opted in.

## Where to look

- [src/CodingWithCalvin.MCPServer.Server/Tools/DebuggerTools.cs](src/CodingWithCalvin.MCPServer.Server/Tools/DebuggerTools.cs)
- [src/CodingWithCalvin.MCPServer.Shared/Models/DebuggerModels.cs](src/CodingWithCalvin.MCPServer.Shared/Models/DebuggerModels.cs)
- [README.md](README.md)

## Review focus

A function breakpoint can stay pending until symbols load and targets method entry. File and line operations cannot manage it in the same way.

## Suggested verification

Exercise a normal file, an accepted virtual position and a rejected position with and without a fallback. Check that conditions and hit counts follow the breakpoint that was actually created.

## Scope

Branch **fix/xppsource-breakpoints** at 3738435608b2. This draft is scoped to the existing personal fork. The documentation commit leaves the implementation unchanged.

The review notes describe the saved revision. Application tests and deployment checks remain pending.
