// Copyright (c) .NET Foundation. All rights reserved.
// Licensed under the Apache License, Version 2.0. See License.txt in the project root for license information.

using Microsoft.FxCop.Sdk;
using System.Reflection;

namespace Microsoft.Web.FxCop
{
    public class DoNotUseFinalizersRule : IntrospectionRule
    {
        public DoNotUseFinalizersRule()
            : base("DoNotUseFinalizers")
        {
        }

        public override ProblemCollection Check(Member member)
        {
            Method method = member as Method;
            if (method != null && method.Name.ToString() == "Finalize")
            {
                // Access the declaring type through reflection as the direct property is no longer available
                var declaringType = method.GetType().GetProperty("DeclaringType")?.GetValue(method);
                string typeName = declaringType != null ? declaringType.GetType().GetProperty("FullName")?.GetValue(declaringType)?.ToString() : "Unknown";
                Problems.Add(new Problem(GetResolution(typeName), member.ToString()));
            }

            return Problems;
        }

        private string GetResolution(string typeName)
        {
            return string.Format("Type '{0}' implements a finalizer which is discouraged for performance reasons.", typeName);
        }
    }
}
