#region License
/*
    This file is part of GnuPG.Net, a fork of GpgApi.

    GnuPG.Net is free software: you can redistribute it and/or modify
    it under the terms of the GNU General Public License as published by
    the Free Software Foundation, version 3 of the License.

    GnuPG.Net is distributed in the hope that it will be useful,
    but WITHOUT ANY WARRANTY; without even the implied warranty of
    MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the
    GNU General Public License for more details.

    You should have received a copy of the GNU General Public License
    along with GnuPG.Net. If not, see <http://www.gnu.org/licenses/>.
*/
#endregion License

using System;
using System.Linq;
using System.Reflection;
using GpgApi;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace GnuPG.Net.Tests
{
    [TestClass]
    public class AccessibilityTest
    {
        private static readonly String[] OperationHooks = { "Arguments", "BeforeStartProcess", "ProcessLine" };

        [TestMethod]
        public void OperationHooks_ArePrivateProtected()
        {
            var types = typeof(GpgInterface).Assembly.GetTypes()
                .Where(t => typeof(GpgInterface).IsAssignableFrom(t));

            Int32 checkedCount = 0;
            foreach (Type type in types)
            {
                foreach (MethodInfo method in type.GetMethods(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly)
                    .Where(m => OperationHooks.Contains(m.Name)))
                {
                    Assert.IsTrue(method.IsFamilyAndAssembly, type.Name + "." + method.Name + " should be private protected");
                    checkedCount++;
                }
            }

            Assert.IsTrue(checkedCount > 0, "No operation hooks found");
        }

        [TestMethod]
        public void AbstractKeySignable_ConstructorIsPrivateProtected()
        {
            ConstructorInfo ctor = typeof(AbstractKeySignable).GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
            Assert.IsNotNull(ctor);
            Assert.IsTrue(ctor.IsFamilyAndAssembly);
        }
    }
}
