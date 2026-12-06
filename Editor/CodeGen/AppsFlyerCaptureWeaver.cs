using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace Unity.Almedia.AppsFlyer.CodeGen
{
    // Adds AppsFlyer.AlmediaCaptureHook (core types only, no reference to us) and calls it first in each target.
    internal static class AppsFlyerCaptureWeaver
    {
        internal const string TypeName = "AppsFlyerSDK.AppsFlyer";
        internal const string HookFieldName = "AlmediaCaptureHook";
        private const string StringMap = "System.Collections.Generic.Dictionary`2<System.String,System.String>";

        // AppsFlyer 7's public entry points; the hook receives the method name and its first two arguments.
        // An optional target that changed shape is skipped with a warning instead of turning all capture off.
        private static readonly (string Name, string[] Parameters, bool Optional)[] Targets =
        {
            ("logEvent", new[] { "System.String", StringMap, "System.Boolean" }, false),
            ("logAdRevenue", new[] { "AppsFlyerSDK.AFAdRevenueData", StringMap }, false),
            ("stop", new[] { "System.Boolean" }, false),
            ("validateAndLogInAppPurchase", new[] { "AppsFlyerSDK.IAFPurchaseDetails", StringMap }, true)
        };

        internal enum Outcome
        {
            NotFound,
            AlreadyWoven,
            Woven,
            UnexpectedShape
        }

        internal static Outcome Weave(ModuleDefinition module, out string detail)
        {
            detail = null;
            var type = module.GetType(TypeName);
            // AppsFlyer 6.x has no logEvent: that version is captured through its bridge instead.
            if (type == null || type.Methods.All(m => m.Name != "logEvent")) return Outcome.NotFound;
            if (type.Fields.Any(f => f.Name == HookFieldName)) return Outcome.AlreadyWoven;

            var methods = Targets.Select(t => Find(type, t.Name, t.Parameters)).ToArray();
            for (var i = 0; i < Targets.Length; i++)
            {
                if (methods[i] != null) continue;
                if (Targets[i].Optional)
                {
                    detail = $"AppsFlyer.{Targets[i].Name} has an unexpected shape; those calls are not captured.";
                    continue;
                }
                detail = $"AppsFlyer.{Targets[i].Name} has an unexpected shape; AppsFlyer events are not captured.";
                return Outcome.UnexpectedShape;
            }

            var hookType = ActionOf3(module, out var invoke);
            var hook = new FieldDefinition(HookFieldName, FieldAttributes.Public | FieldAttributes.Static, hookType);
            type.Fields.Add(hook);
            for (var i = 0; i < Targets.Length; i++)
                if (methods[i] != null) CallHookFirst(methods[i], Targets[i].Name, hook, invoke, module);
            return Outcome.Woven;
        }

        private static MethodDefinition Find(TypeDefinition type, string name, string[] parameters)
            => type.Methods.FirstOrDefault(m =>
                m.Name == name && m.IsStatic && m.IsPublic && m.HasBody && m.Body.Instructions.Count > 0
                && m.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(parameters));

        // if (AlmediaCaptureHook != null) AlmediaCaptureHook(name, arg0, arg1); then the original body.
        private static void CallHookFirst(MethodDefinition method, string name, FieldReference hook, MethodReference invoke,
            ModuleDefinition module)
        {
            var il = method.Body.GetILProcessor();
            var first = method.Body.Instructions[0];
            void Emit(Instruction instruction) => il.InsertBefore(first, instruction);

            Emit(il.Create(OpCodes.Ldsfld, hook));
            Emit(il.Create(OpCodes.Brfalse, first));
            Emit(il.Create(OpCodes.Ldsfld, hook));
            Emit(il.Create(OpCodes.Ldstr, name));
            for (var i = 0; i < 2; i++)
            {
                if (i >= method.Parameters.Count)
                {
                    Emit(il.Create(OpCodes.Ldnull));
                    continue;
                }
                var parameter = method.Parameters[i];
                Emit(il.Create(OpCodes.Ldarg, parameter));
                if (parameter.ParameterType.IsValueType) Emit(il.Create(OpCodes.Box, module.ImportReference(parameter.ParameterType)));
            }
            Emit(il.Create(OpCodes.Callvirt, invoke));
        }

        // Action<string, object, object>, scoped to the module's own core library.
        private static TypeReference ActionOf3(ModuleDefinition module, out MethodReference invoke)
        {
            var scope = module.GetTypeReferences().FirstOrDefault(t => t.FullName == "System.Action`3")?.Scope
                        ?? module.TypeSystem.CoreLibrary;
            var action = new TypeReference("System", "Action`3", module, scope);
            for (var i = 1; i <= 3; i++) action.GenericParameters.Add(new GenericParameter("T" + i, action));

            var instance = new GenericInstanceType(action);
            instance.GenericArguments.Add(module.TypeSystem.String);
            instance.GenericArguments.Add(module.TypeSystem.Object);
            instance.GenericArguments.Add(module.TypeSystem.Object);

            invoke = new MethodReference("Invoke", module.TypeSystem.Void, instance) { HasThis = true };
            foreach (var parameter in action.GenericParameters) invoke.Parameters.Add(new ParameterDefinition(parameter));
            return instance;
        }
    }
}
