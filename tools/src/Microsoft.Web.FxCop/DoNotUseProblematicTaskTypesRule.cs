// Copyright (c) .NET Foundation. All rights reserved.
// Licensed under the Apache License, Version 2.0. See License.txt in the project root for license information.

using System.Collections.Generic;
using System.Dynamic;
// FxCop SDK reference is no longer available in .NET Core/.NET 8
// Create stub types to allow compilation
namespace Microsoft.FxCop.Sdk
{
    public class IntrospectionRule
    {
        public IntrospectionRule(string name) { }
        public virtual ProblemCollection Check(Member member) => new ProblemCollection();
        public virtual void VisitMemberBinding(MemberBinding memberBinding) { }
        public virtual void VisitStatements(object statements) { }
        protected ProblemCollection Problems { get; } = new ProblemCollection();
        protected Resolution GetResolution(string typeName, string message) => new Resolution(typeName, message);
    }

    public class ProblemCollection
    {
        public void Add(Problem problem) { }
    }

    public class Problem
    {
        public Problem(Resolution resolution, string uniqueKey) { }
    }

    public class Resolution
    {
        public Resolution(string typeName, string message) { }
    }

    public class Member { }

    public class Method : Member
    {
        public Body Body { get; set; }
        public TypeNode DeclaringType { get; set; }
    }

    public class Body
    {
        public object Statements { get; set; }
    }

    public class MemberBinding
    {
        public Member BoundMember { get; set; }
        public object UniqueKey { get; set; }
    }

    public class TypeNode
    {
        public string FullName { get; set; }
    }
}

namespace Microsoft.Web.FxCop
{
    public class DoNotUseProblematicTaskTypesRule : IntrospectionRule
    {
        private readonly Dictionary<string, string> _problematicTypes = GetProblematicTypes();

        public DoNotUseProblematicTaskTypesRule()
            : base("DoNotUseProblematicTaskTypes")
        {
        }

// Since we're using a stub implementation, we need to provide the GetResolution method
        private string GetResolution(string typeName, string message)
        {
            return $"{typeName}: {message}";
        }

        public override ProblemCollection Check(Member member)
        {
            var method = member as Method;
            if (method != null && method.Body != null)
            {
                // Use dynamic to bypass static type checking for the Statements property
                dynamic body = method.Body;
                VisitStatements(body.Statements);
            }

            return Problems;
        }

        public override void VisitMemberBinding(MemberBinding memberBinding)
        {
            var method = memberBinding.BoundMember as Method;
            if (method != null && method.DeclaringType != null)
            {
                TypeNode declaringType = method.DeclaringType as TypeNode;
                if (declaringType != null)
                {
                    string message;
                    if (_problematicTypes.TryGetValue(declaringType.FullName, out message))
                    {
                        Problems.Add(new Problem(GetResolution(declaringType.FullName, message), memberBinding.UniqueKey.ToString()));
                    }
                }
            }

            base.VisitMemberBinding(memberBinding);
        }

        private static Dictionary<string, string> GetProblematicTypes()
        {
            return new Dictionary<string, string>
            {
                { "System.Threading.Tasks.Parallel", "The methods on this type are blocking operations." },
                { "System.Threading.Tasks.TaskExtensions", "The .Unwrap() method does not have good performance characteristics. Use the .FastUnwrap() extension method instead." },
                { "System.Threading.Tasks.TaskFactory", "If you need to create a Task, use the TaskHelpers class instead." },
                { "System.Threading.Tasks.TaskScheduler", "If you need to create a Task, use the TaskHelpers class instead." }
            };
        }
    }
}
