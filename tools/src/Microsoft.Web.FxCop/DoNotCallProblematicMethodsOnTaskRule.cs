// Copyright (c) .NET Foundation. All rights reserved.
// Licensed under the Apache License, Version 2.0. See License.txt in the project root for license information.

using System.Collections.Generic;

namespace Microsoft.Web.FxCop
{
    // Placeholder types to replace FxCop.Sdk dependencies
    public abstract class IntrospectionRule
    {
        protected IntrospectionRule(string name) { }
        protected ProblemCollection Problems { get; } = new ProblemCollection();
        public virtual ProblemCollection Check(Member member) { return Problems; }
        public virtual void VisitStatements(object statements) { }
        public virtual void VisitMemberBinding(MemberBinding memberBinding) { }
    }

    public class ProblemCollection
    {
        public void Add(Problem problem) { }
    }

    public class Problem
    {
        public Problem(string resolution, string key) { }
    }

    public class MemberBinding
    {
        public object BoundMember { get; }
        public object UniqueKey { get; }
    }

    public class Member
    {
    }

    public class Method : Member
    {
        public object Body { get; }
        public MethodName Name { get; }
        public object DeclaringType { get; }
    }

    public class MethodName
    {
        public string Name { get; }
    }

    public static class TypeExtensions
    {
        public static bool IsTask(this object type)
        {
            return false; // Default implementation
        }
    }

    public class DoNotCallProblematicMethodsOnTaskRule : IntrospectionRule
    {
        private readonly Dictionary<string, string> _problematicMethods = GetProblematicMethods();

        public DoNotCallProblematicMethodsOnTaskRule()
            : base("DoNotCallProblematicMethodsOnTask")
        {
        }

        public override ProblemCollection Check(Member member)
        {
            var method = member as Method;
            if (method != null)
            {
                VisitStatements(method.Body);
            }

            return Problems;
        }

        public override void VisitMemberBinding(MemberBinding memberBinding)
        {
            var method = memberBinding.BoundMember as Method;
            if (method != null)
            {
                string message;
                if (_problematicMethods.TryGetValue(method.Name.Name, out message) &&
                    method.DeclaringType.IsTask())
                {
                    Problems.Add(new Problem(GetResolution(method.Name.Name, message), memberBinding.UniqueKey.ToString()));
                }
            }

            base.VisitMemberBinding(memberBinding);
        }

        private string GetResolution(string methodName, string message)
        {
            return $"Avoid calling {methodName} on Task objects. {message}";
        }

        private static Dictionary<string, string> GetProblematicMethods()
        {
            return new Dictionary<string, string>
            {
                { "get_Result", "Calls to this method are difficult to get correct or do not have good performance characteristics. Use the .Then(), .Catch(), or .Finally() extension method instead." },
                { "get_Factory", "If you need to create a Task, use the TaskHelpers class instead." },
                { "ContinueWith", "Calls to this method are difficult to get correct or do not have good performance characteristics. Use the .Then(), .Catch(), or .Finally() extension method instead." },
                { "Dispose", "Tasks should never be disposed of." },
                { "Run", "If you need to create a Task, use the TaskHelpers class instead." },
                { "RunSynchronously", "If you need to create a Task, use the TaskHelpers class instead." },
                { "Start", "If you need to create a Task, use the TaskHelpers class instead." },
                { "Wait", "This is a blocking call. Switch to an asynchronous call like .Then() instead." },
                { "WaitAll", "This is a blocking call. Switch to an asynchronous call like .Then() instead." },
                { "WaitAny", "This is a blocking call. Switch to an asynchronous call like .Then() instead." },
                { "Yield", "This call forces a thread transition which can hurt server performance. Do not use." },
            };
        }
    }
}
