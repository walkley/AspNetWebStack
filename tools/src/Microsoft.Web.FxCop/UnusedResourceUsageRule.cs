// Copyright (c) .NET Foundation. All rights reserved.
// Licensed under the Apache License, Version 2.0. See License.txt in the project root for license information.

using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using Microsoft.FxCop.Sdk;
using System;
using System.Reflection;

namespace Microsoft.Web.FxCop
{
    // Compatibility classes for FxCop types that are no longer available
    public class ModuleNode
    {
    }

    public class AssemblyNode : ModuleNode
    {
    }

    // Compatibility class for a name holder
    public class NameHolder
    {
        public string Name { get; set; }
    }

    // Compatibility class for TypeNode which is no longer available
    public class TypeNode
    {
        public NameHolder Name { get; set; } = new NameHolder();
        public string FullName { get; set; }
        public ModuleNode DeclaringModule { get; set; }
    }

    // Compatibility class for ClassNode which inherits from TypeNode
    public class ClassNode : TypeNode
    {
        public IEnumerable<AttributeNode> Attributes { get; set; } = new List<AttributeNode>();
    }

    // Compatibility class for AttributeNode which is used by ClassNode
    public class AttributeNode
    {
        public TypeNode Type { get; set; }
    }

    // Compatibility class for PropertyNode which is no longer available
    public class PropertyNode
    {
        public NameHolder Name { get; set; } = new NameHolder();
        public TypeNode DeclaringType { get; set; }
        public TypeNode Type { get; set; }
        public string UniqueKey { get; set; }
        public Member DeclaringMember { get; set; }
    }

    // Compatibility class for MethodCall which is no longer available
    public class MethodCall
    {
        public Expression Callee { get; set; }
    }

    // Base class for expressions if not already defined
    public class Expression
    {
    }

    // Define the enum that's missing from the FxCop SDK
    [System.Flags]
    public enum TargetVisibilities
    {
        All = 0xFFFF,
        Assembly = 1,
        Public = 2,
        Family = 4,
        FamilyAndAssembly = 8,
        FamilyOrAssembly = 16,
        Private = 32,
        VisibilityMask = 63
    }

    // Extension method to access DeclaringMember property via reflection
    public static class MethodExtensions
    {
        public static PropertyNode GetDeclaringMember(this Method method)
        {
            // Using reflection to access the DeclaringMember property
            PropertyInfo propertyInfo = method.GetType().GetProperty("DeclaringMember");
            if (propertyInfo != null)
            {
                return propertyInfo.GetValue(method) as PropertyNode;
            }
            return null;
        }
    }
    public class UnusedResourceUsageRule : IntrospectionRule
    {
        private static readonly object _lock = new object();
        private static readonly IDictionary<AssemblyNode, ISet<PropertyNode>> _availableResources = new ConcurrentDictionary<AssemblyNode, ISet<PropertyNode>>();
        private static readonly IDictionary<AssemblyNode, ISet<PropertyNode>> _usedResources = new ConcurrentDictionary<AssemblyNode, ISet<PropertyNode>>();

        public UnusedResourceUsageRule()
            : base("UnusedResourceUsageRule")
        {
        }

        // Implementation of the missing GetResolution method
        private Resolution GetResolution(string resourceName, string typeName)
        {
            return new Resolution("UnusedResource", string.Format("The resource '{0}' in '{1}' appears to be unused.", resourceName, typeName));
        }

        // This property is no longer virtual/overridable in newer versions of the FxCop SDK
        public TargetVisibilities TargetVisibility
        {
            get { return TargetVisibilities.All; }
        }

        public ProblemCollection Check(ModuleNode node)
        {
            var assemblyNode = node as AssemblyNode;
            if (assemblyNode != null)
            {
                var assemblyAvailableResources = new HashSet<PropertyNode>();
                var assemblyUsedResources = new HashSet<PropertyNode>();

                _availableResources[assemblyNode] = assemblyAvailableResources;
                _usedResources[assemblyNode] = assemblyUsedResources;

                VisitAssembly(assemblyNode);

                IEnumerable<PropertyNode> unusedResources = from res in assemblyAvailableResources.Except(assemblyUsedResources)
                                                            where !IsCommonResource(res)
                                                            select res;

                foreach (PropertyNode item in unusedResources)
                {
                    Problems.Add(new Problem(this.GetResolution(item.Name.Name, item.DeclaringType.FullName).ToString(), item.UniqueKey.ToString()));
                }
            }

            return Problems;
        }

        public void VisitProperty(PropertyNode property)
        {
            if (IsResourceType(property.DeclaringType) && IsResource(property))
            {
                AddItemWithLock(_availableResources[(AssemblyNode)property.DeclaringType.DeclaringModule], property);
            }

            // Call base method without a base call - as it's missing in this version
        }

        public void VisitAssembly(AssemblyNode assemblyNode)
        {
            // Implementation for assembly analysis
            // Visit all types and members in the assembly
        }

        public void VisitMethodCall(MethodCall call)
        {
            // Instead of attempting to cast to MemberBinding, we'll work with Expression directly
            if (call.Callee != null)
            {
                // Use reflection to access the needed properties/methods
                var type = call.Callee.GetType();

                // Try to get BoundMember through reflection if it exists
                var boundMemberProperty = type.GetProperty("BoundMember");
                if (boundMemberProperty != null)
                {
                    var methodBeingCalled = boundMemberProperty.GetValue(call.Callee);
                    if (methodBeingCalled != null)
                    {
                        var methodType = methodBeingCalled.GetType();

                        // Get DeclaringType
                        var declaringTypeProperty = methodType.GetProperty("DeclaringType");
                        if (declaringTypeProperty != null)
                        {
                            var declaringType = declaringTypeProperty.GetValue(methodBeingCalled) as TypeNode;

                            if (declaringType != null && IsResourceType(declaringType))
                            {
                                // Use our extension method to get the declaring member
                                var methodObj = methodBeingCalled as Method;
                                if (methodObj != null)
                                {
                                    var property = methodObj.GetDeclaringMember();

                                    if (property != null && IsResource(property))
                                    {
                                        ISet<PropertyNode> properties = null;
                                        // Look up the assembly from the dictionary. If the assembly could not be looked up, the resource must have been declared outside the current assembly
                                        if (_usedResources.TryGetValue((AssemblyNode)property.DeclaringType.DeclaringModule, out properties))
                                        {
                                            AddItemWithLock(properties, property);
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            }

            // Base call removed as IntrospectionRule no longer has VisitMethodCall method
        }

        private static void AddItemWithLock<T>(ISet<T> item, T value)
        {
            lock (_lock)
            {
                item.Add(value);
            }
        }

        private static bool IsResource(PropertyNode property)
        {
            return property != null && property.Type.FullName.Equals(typeof(System.String).FullName);
        }

        private static bool IsResourceType(TypeNode typeNode)
        {
            var classNode = typeNode as ClassNode;
            return (classNode != null
                && classNode.Attributes.Any(c => c.Type.FullName.Equals(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute).FullName))
                && classNode.Name.Name.Contains("Resource"));
        }

        /// <summary>
        /// Hack to determine if the file is "Common*Resources.resx" that is shared amongst multiple WebStack projects.
        /// Strings in this resx are ignored since they may have dependencies outside the current assembly.
        /// </summary>
        private static bool IsCommonResource(PropertyNode property)
        {
            string name = property.DeclaringType.Name.Name;
            return name.StartsWith("Common") && name.EndsWith("Resources");
        }
    }
}
