using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Unity.CompilationPipeline.Common.Diagnostics;
using Unity.CompilationPipeline.Common.ILPostProcessing;

namespace Unity.Almedia.AppsFlyer.CodeGen
{
    // Never fails a build: anything unexpected returns the assembly unchanged with a warning.
    internal sealed class AppsFlyerCaptureILPostProcessor : ILPostProcessor
    {
        private const string AppsFlyerAssembly = "AppsFlyer";

        public override ILPostProcessor GetInstance() => this;

        public override bool WillProcess(ICompiledAssembly compiledAssembly) => compiledAssembly.Name == AppsFlyerAssembly;

        public override ILPostProcessResult Process(ICompiledAssembly compiledAssembly)
        {
            if (!WillProcess(compiledAssembly)) return null;
            var input = compiledAssembly.InMemoryAssembly;
            if (input?.PeData == null) return null;
            var symbols = input.PdbData != null;

            try
            {
                using (var resolver = Resolver(compiledAssembly))
                using (var assembly = AssemblyDefinition.ReadAssembly(new MemoryStream(input.PeData), new ReaderParameters
                       {
                           SymbolStream = symbols ? new MemoryStream(input.PdbData) : null,
                           SymbolReaderProvider = symbols ? new PortablePdbReaderProvider() : null,
                           ReadSymbols = symbols,
                           AssemblyResolver = resolver,
                           ReadingMode = ReadingMode.Immediate
                       }))
                {
                    switch (AppsFlyerCaptureWeaver.Weave(assembly.MainModule, out var detail))
                    {
                        case AppsFlyerCaptureWeaver.Outcome.Woven:
                            var pe = new MemoryStream();
                            var pdb = new MemoryStream();
                            assembly.Write(pe, new WriterParameters
                            {
                                SymbolWriterProvider = symbols ? new PortablePdbWriterProvider() : null,
                                SymbolStream = symbols ? pdb : null,
                                WriteSymbols = symbols
                            });
                            return new ILPostProcessResult(new InMemoryAssembly(pe.ToArray(), symbols ? pdb.ToArray() : null),
                                detail == null ? new List<DiagnosticMessage>() : new List<DiagnosticMessage> { Warning(detail) });
                        case AppsFlyerCaptureWeaver.Outcome.UnexpectedShape:
                            return Unchanged(input, detail);
                        default:
                            return null;
                    }
                }
            }
            catch (Exception e)
            {
                return Unchanged(input, $"could not weave {compiledAssembly.Name}: {e.GetType().Name}: {e.Message}");
            }
        }

        private static ILPostProcessResult Unchanged(InMemoryAssembly input, string warning)
            => new ILPostProcessResult(new InMemoryAssembly(input.PeData, input.PdbData),
                new List<DiagnosticMessage> { Warning(warning) });

        private static DiagnosticMessage Warning(string warning)
            => new DiagnosticMessage { DiagnosticType = DiagnosticType.Warning, MessageData = "Almedia AppsFlyer capture: " + warning };

        private static DefaultAssemblyResolver Resolver(ICompiledAssembly compiledAssembly)
        {
            var resolver = new DefaultAssemblyResolver();
            foreach (var directory in compiledAssembly.References.Select(Path.GetDirectoryName).Distinct())
                if (!string.IsNullOrEmpty(directory)) resolver.AddSearchDirectory(directory);
            return resolver;
        }
    }
}
