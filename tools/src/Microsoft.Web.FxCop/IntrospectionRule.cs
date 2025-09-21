// Copyright (c) .NET Foundation. All rights reserved.
// Licensed under the Apache License, Version 2.0. See License.txt in the project root for license information.

using Microsoft.FxCop.Sdk;

namespace Microsoft.Web.FxCop
{
    public abstract class WebIntrospectionRule : IntrospectionRule
    {
        protected WebIntrospectionRule(string name)
            : base(name)
        {
            // Initialize properties here if needed
        }

        public string TargetNamespace => "Microsoft.Web.FxCop.Rules";
    }
}
