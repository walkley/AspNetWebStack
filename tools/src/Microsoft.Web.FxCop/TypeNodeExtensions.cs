// Copyright (c) .NET Foundation. All rights reserved.
// Licensed under the Apache License, Version 2.0. See License.txt in the project root for license information.

using System;
using System.Diagnostics.Contracts;
using System.Linq;
using System.Reflection;
using Microsoft.FxCop.Sdk;

namespace Microsoft.Web.FxCop
{
    internal static class FrameworkAssemblies
    {
        private static AssemblyNode _mscorlib;

        public static AssemblyNode Mscorlib
        {
            get
            {
                if (_mscorlib == null)
                {
                    // We'll initialize this when needed through GetTaskAssembly
                }
                return _mscorlib;
            }
            internal set
            {
                _mscorlib = value;
            }
        }
    }

    internal class Identifier
    {
        private readonly string _name;

        private Identifier(string name)
        {
            _name = name;
        }

        public static Identifier For(string name)
        {
            return new Identifier(name);
        }

        public override string ToString()
        {
            return _name;
        }
    }

    public static class TypeNodeExtensions
    {
        private const string TaskPortableAssembly = "System.Threading.Tasks";
        private const string TaskNamespace = "System.Threading.Tasks";
        private const string TaskType = "Task";
        private const string TaskGenericType = "Task`1";
        private static readonly object _taskLock = new object();

        private static TypeNode _task;
        private static TypeNode _taskGeneric;

        public static bool IsTask(this TypeNode type)
        {
            if (IsTypeAbstract(type))
            {
                // Short-circuit because Task is not an abstract type.
                //
                // This also avoids NREs when the passed type is an interface. May be passed an interface when caller
                // encounters a method that is explicitly implemented e.g. Dispose() is not visible directly on
                // JsonReader though JsonReader implements System.IDisposable. Interfaces such as IDisposable are
                // defined very low in the module hierarchy, leading to NREs in GetTaskAssembly(). Therefore, use only
                // concrete types to initialize the fields.
                return false;
            }

            EnsureTaskTypesInitialized(type);
            return IsTaskCore(type);
        }

        private static bool IsTaskCore(TypeNode type)
        {
            Contract.Assert(_task != null);
            Contract.Assert(_taskGeneric != null);

            if (GetNameUniqueIdKey(type) == GetNameUniqueIdKey(_task))
            {
                return true;
            }

            if (!IsTypeGeneric(type))
            {
                return false;
            }

            object templateArgs = GetTemplateArgumentsObject(type);
            TypeNode targetType = InvokeGetGenericTemplateInstance(_taskGeneric, _taskGeneric.DeclaringModule, templateArgs);
            return GetNameUniqueIdKey(targetType) == GetNameUniqueIdKey(type);
        }

        private static object GetNameUniqueIdKey(TypeNode type)
        {
            // Access the Name property through reflection as it might have changed in the newer FxCop SDK
            var nameProperty = type.GetType().GetProperty("Name");
            if (nameProperty != null)
            {
                var name = nameProperty.GetValue(type);
                var uniqueIdKeyProperty = name.GetType().GetProperty("UniqueIdKey");
                if (uniqueIdKeyProperty != null)
                {
                    return uniqueIdKeyProperty.GetValue(name);
                }
            }

// Fallback to using ToString() if reflection fails
            return type.ToString();
        }

        private static void EnsureTaskTypesInitialized(TypeNode type)
        {
            lock (_taskLock)
            {
                if (_task == null)
                {
                    Contract.Assert(_task == null);
                    Contract.Assert(_taskGeneric == null);

                    AssemblyNode taskAssembly = GetTaskAssembly(type);
                    Contract.Assert(taskAssembly != null);

                    _task = GetTypeNode(taskAssembly, TaskNamespace, TaskType);
                    _taskGeneric = GetTypeNode(taskAssembly, TaskNamespace, TaskGenericType);

                    Contract.Assert(_task != null);
                    Contract.Assert(_taskGeneric != null);
                }
            }
        }

        private static TypeNode GetTypeNode(AssemblyNode assembly, string ns, string name)
        {
            Contract.Assert(assembly != null);

            // Use reflection to find the appropriate GetType method and call it
            var methodInfo = assembly.GetType().GetMethods()
                .FirstOrDefault(m => m.Name == "GetType" && m.GetParameters().Length == 2);

            if (methodInfo != null)
            {
                // Original method signature with 2 parameters is available
                return (TypeNode)methodInfo.Invoke(assembly, new object[] { Identifier.For(ns), Identifier.For(name) });
            }

            // Try the single parameter version as fallback (namespace.name)
            methodInfo = assembly.GetType().GetMethods()
                .FirstOrDefault(m => m.Name == "GetType" && m.GetParameters().Length == 1);

            if (methodInfo != null)
            {
                string fullName = string.IsNullOrEmpty(ns) ? name : ns + "." + name;
                return (TypeNode)methodInfo.Invoke(assembly, new object[] { Identifier.For(fullName) });
            }

            throw new NotSupportedException("Could not find a compatible GetType method on AssemblyNode");
        }

        private static bool IsTypeGeneric(TypeNode type)
        {
            // Access the IsGeneric property through reflection as it might have changed in the newer FxCop SDK
            var isGenericProperty = type.GetType().GetProperty("IsGeneric");
            if (isGenericProperty != null)
            {
                return (bool)isGenericProperty.GetValue(type);
            }

            // Fallback: check if the type name contains a backtick followed by a number
            // which is the standard naming convention for generic types
            var typeName = type.ToString();
            return typeName.Contains("`");
        }

        private static object GetTemplateArgumentsObject(TypeNode type)
        {
            // Access the ConsolidatedTemplateArguments property through reflection
            PropertyInfo templateArgsProperty = type.GetType().GetProperty("ConsolidatedTemplateArguments");
            if (templateArgsProperty != null)
            {
                return templateArgsProperty.GetValue(type);
            }

            // Fallback to TemplateArguments if ConsolidatedTemplateArguments is not available
            PropertyInfo templateArgsProperty2 = type.GetType().GetProperty("TemplateArguments");
            if (templateArgsProperty2 != null)
            {
                return templateArgsProperty2.GetValue(type);
            }

            throw new InvalidOperationException("Could not retrieve template arguments from TypeNode");
        }

        private static TypeNode InvokeGetGenericTemplateInstance(TypeNode typeNode, object module, object templateArgs)
        {
            // Use reflection to call the GetGenericTemplateInstance method
            MethodInfo method = typeNode.GetType().GetMethod("GetGenericTemplateInstance");

            if (method != null)
            {
                return (TypeNode)method.Invoke(typeNode, new[] { module, templateArgs });
            }

            throw new InvalidOperationException("Could not find GetGenericTemplateInstance method on TypeNode");
        }

        private static bool IsTypeAbstract(TypeNode type)
        {
            // Access the IsAbstract property through reflection as it might have changed in the newer FxCop SDK
            var isAbstractProperty = type.GetType().GetProperty("IsAbstract");
            if (isAbstractProperty != null)
            {
                return (bool)isAbstractProperty.GetValue(type);
            }

            // Fallback to checking if it's an interface, which is considered abstract
            var isInterfaceProperty = type.GetType().GetProperty("IsInterface");
            if (isInterfaceProperty != null && (bool)isInterfaceProperty.GetValue(type))
            {
                return true;
            }

            return false;
        }

        private static string GetModuleName(object module)
        {
            // Access the Name property through reflection
            var nameProperty = module.GetType().GetProperty("Name");
            if (nameProperty != null)
            {
                var name = nameProperty.GetValue(module);
                return name?.ToString() ?? string.Empty;
            }
            return string.Empty;
        }

        private static System.Collections.IEnumerable GetAssemblyReferences(object module)
        {
            // Access the AssemblyReferences property through reflection
            var referencesProperty = module.GetType().GetProperty("AssemblyReferences");
            if (referencesProperty != null)
            {
                return referencesProperty.GetValue(module) as System.Collections.IEnumerable;
            }
            return null;
        }

        private static AssemblyNode GetTaskAssembly(TypeNode type)
        {
            AssemblyNode taskAssembly = null;

            // Initialize Mscorlib assembly if not already set
            if (FrameworkAssemblies.Mscorlib == null)
            {
                // Find mscorlib or System.Private.CoreLib from references
                var moduleType = type.DeclaringModule.GetType();
                var nameProperty = moduleType.GetProperty("Name");
                string moduleName = nameProperty != null ?
                    nameProperty.GetValue(type.DeclaringModule)?.ToString() : string.Empty;

                if (moduleName == "mscorlib" || moduleName == "System.Private.CoreLib")
                {
                    // The current module is mscorlib
                    var containingAssemblyProperty = moduleType.GetProperty("ContainingAssembly");
                    if (containingAssemblyProperty != null)
                    {
                        FrameworkAssemblies.Mscorlib = (AssemblyNode)containingAssemblyProperty.GetValue(type.DeclaringModule);
                    }
                }
                else
                {
                    // Look for mscorlib in references
                    var referencesProperty = moduleType.GetProperty("AssemblyReferences");
                    if (referencesProperty != null)
                    {
                        var references = referencesProperty.GetValue(type.DeclaringModule) as System.Collections.IEnumerable;
                        if (references != null)
                        {
                            foreach (var reference in references)
                            {
                                var refType = reference.GetType();
                                var refNameProperty = refType.GetProperty("Name");
                                var refName = refNameProperty?.GetValue(reference)?.ToString();

                                if (refName == "mscorlib" || refName == "System.Private.CoreLib")
                                {
                                    var assemblyProperty = refType.GetProperty("Assembly");
                                    if (assemblyProperty != null)
                                    {
                                        FrameworkAssemblies.Mscorlib = (AssemblyNode)assemblyProperty.GetValue(reference);
                                        break;
                                    }
                                }
                            }
                        }
                    }
                }
            }

            // Check if the type's located in mscorlib
            TypeNode taskTypeNode = FrameworkAssemblies.Mscorlib != null ?
                GetTypeNode(FrameworkAssemblies.Mscorlib, TaskNamespace, TaskGenericType) : null;

            if (taskTypeNode != null)
            {
                taskAssembly = FrameworkAssemblies.Mscorlib;
            }
            else if (GetModuleName(type.DeclaringModule).Equals(TaskPortableAssembly))
            {
                // If the type is a type in the portable assembly, no need to loop through the assembly references
                var containingAssemblyProperty = type.DeclaringModule.GetType().GetProperty("ContainingAssembly");
                if (containingAssemblyProperty != null)
                {
                    taskAssembly = (AssemblyNode)containingAssemblyProperty.GetValue(type.DeclaringModule);
                }
            }
            else
            {
                var assemblyReferences = GetAssemblyReferences(type.DeclaringModule);
                var assemblyReference = assemblyReferences
                                            ?.Cast<object>()
                                            .FirstOrDefault(reference => {
                                                var refNameProperty = reference.GetType().GetProperty("Name");
                                                var refName = refNameProperty?.GetValue(reference)?.ToString();
                                                return refName != null && refName.Equals(TaskPortableAssembly, StringComparison.Ordinal);
                                            });
                Contract.Assert(assemblyReference != null);
                var assemblyProperty = assemblyReference.GetType().GetProperty("Assembly");
                if (assemblyProperty != null)
                {
                    taskAssembly = (AssemblyNode)assemblyProperty.GetValue(assemblyReference);
                }
            }

            Contract.Assert(taskAssembly != null);
            return taskAssembly;
        }
    }
}
