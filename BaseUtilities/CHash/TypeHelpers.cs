/*
 * Copyright 2017-2026 EDDiscovery development team
 *
 * Licensed under the Apache License, Version 2.0 (the "License"); you may not use this
 * file except in compliance with the License. You may obtain a copy of the License at
 *
 * http://www.apache.org/licenses/LICENSE-2.0
 * 
 * Unless required by applicable law or agreed to in writing, software distributed under
 * the License is distributed on an "AS IS" BASIS, WITHOUT WARRANTIES OR CONDITIONS OF
 * ANY KIND, either express or implied. See the License for the specific language
 * governing permissions and limitations under the License.
 */

using QuickJSON.Utils;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace BaseUtils
{
    public static partial class TypeHelpers
    {
        // find matching functions across all members of a class having this set of parameters
        static public MethodInfo FindMember(this MemberInfo[] methods, Type[] paras)    
        {
            foreach (var memberinfo in methods)
            {
                MethodInfo mi = (MethodInfo)memberinfo;
                ParameterInfo[] p = mi.GetParameters();
                if (p.Length == paras.Length)
                {
                    int i = 0;
                    for (; i < p.Length; i++)
                    {
                        if (p[i].ParameterType != paras[i])
                            break;
                    }

                    if (i == p.Length)
                        return mi;
                }
            }

            return null;
        }

        // does this member declare this member
        static public bool IsDeclared(this Type t, string membername)
        {
            MemberInfo[] mi = t.GetMember(membername, BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly);
            return mi.Length > 0;
        }

        static public T ParseEnum<T>(this string value)
        {
            return (T)Enum.Parse(typeof(T), value, true);
        }

        static public T SafeParseEnum<T>(this string value)
        {
            try
            {
                return (T)Enum.Parse(typeof(T), value, true);
            }
            catch
            {
                return default(T);
            }
        }

        static public Type FieldPropertyType(this MemberInfo mi)        // from member info for properties/fields return type
        {
            if (mi.MemberType == System.Reflection.MemberTypes.Property)
                return ((System.Reflection.PropertyInfo)mi).PropertyType;
            else if (mi.MemberType == System.Reflection.MemberTypes.Field)
                return ((System.Reflection.FieldInfo)mi).FieldType;
            else
                return null;
        }

        // field or property.
        static public bool TryGetValue<T>(object instance, string fieldorproperty, out T value, BindingFlags flags = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static)
        {
            if (TryGetValue(instance,fieldorproperty, out object valueo) && valueo.GetType() == typeof(T))
            {
                value = (T)valueo;
                return true;
            }
            else
            {
                value = default(T);
                return false;
            }
        }

        static public bool TryGetValue(object instance, string fieldorproperty, out object value, BindingFlags flags = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static)
        {
            MemberInfo mi = instance.GetType().GetField(fieldorproperty, flags);
            if (mi == null)
                mi = instance.GetType().GetProperty(fieldorproperty, flags);
            return TryGetValue(mi, instance, out value);
        }

        static public bool TryGetValue(MemberInfo mi, object instance, out object value)
        {
            if (mi != null)
            {
                if (mi.MemberType == MemberTypes.Property)
                {
                    var pi = (System.Reflection.PropertyInfo)mi;
                    if (pi.GetMethod != null)
                    {
                        value = ((System.Reflection.PropertyInfo)mi).GetValue(instance);
                        return true;
                    }
                }
                else
                {
                    value = ((System.Reflection.FieldInfo)mi).GetValue(instance);
                    return true;
                }
            }
            
            value = null;
            return false;
        }

        // given a member of fields/property, set value in instance
        public static bool SetValue(this MemberInfo mi, Object instance,  Object value)   
        {
            try
            {
                if (mi.MemberType == System.Reflection.MemberTypes.Field)
                {
                    var fi = (System.Reflection.FieldInfo)mi;
                    fi.SetValue(instance, value);       // may except
                    return true;
                }
                else if (mi.MemberType == System.Reflection.MemberTypes.Property)
                {
                    var pi = (System.Reflection.PropertyInfo)mi;
                    if (pi.SetMethod != null)
                    {
                        pi.SetValue(instance, value);
                        return true;
                    }
                    else
                        return false;
                }
                else
                    throw new NotSupportedException();
            }
            catch { }
            {
                return false;
            }

        }

        // cls = class type (such as typeof(JTokenExtensions)).. gentype = <T> parameter.  then Invoke with return.Invoke(null,new Object[] { values..}) if static, null = instance if not
        public static MethodInfo CreateGeneric(Type cls, string methodname, Type gentype)
        {
            System.Reflection.MethodInfo method = cls.GetMethod(methodname, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            return method.MakeGenericMethod(gentype);
        }

        public static Object ChangeTo(this Type type, Object value)     // this extends ChangeType to handle nullables.
        {
            Type underlyingtype = Nullable.GetUnderlyingType(type);     // test if its a nullable type (double?)
            if (underlyingtype != null)
            {
                if (value == null)
                    return null;
                else
                    return Convert.ChangeType(value, underlyingtype);
            }
            else
            {
                return Convert.ChangeType(value, type);       // convert to element type, which should work since we checked compatibility
            }
        }

        public static void AddRange<T>(this HashSet<T> hash, IEnumerable<T> items)      // for some reason missing from HashSet
        {
            foreach (var d in items)
                hash.Add(d);
        }

        /// <summary>
        /// Good for value types and arrays of value types
        /// Bad if its a reference type, this means you get the same pointer to the reference in both
        /// </summary>

        public static void CopyPropertiesFields(this Object to, Object from, BindingFlags bf = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                                                            bool properties = true, bool fields = true)
        {
            foreach (MemberInfo mi in from.GetType().GetMembers(bf))
            {
                if (mi.MemberType == MemberTypes.Property && properties)
                {
                    PropertyInfo pi = mi as PropertyInfo;
                    if (pi.CanWrite)    // some properties are get only
                    {
                        // System.Diagnostics.Debug.WriteLine($"TypeHelpers copy property {pi.Name}");
                        if (pi.PropertyType.IsArray)
                        {
                            Array array1 = (Array)pi.GetValue(from);
                            Array array2 = Array.CreateInstance(array1.GetType().GetElementType(), array1.Length);
                            Array.Copy(array1, array2, array1.Length);
                            pi.SetValue(to, array2);
                        }
                        else
                            pi.SetValue(to, pi.GetValue(from));
                    }
                }
                else if (mi.MemberType == MemberTypes.Field && fields)
                {
                    FieldInfo fi = mi as FieldInfo;
                    var ca = fi.GetCustomAttributes(typeof(CompilerGeneratedAttribute), false);     // ignore backing fields of properties by seeing if its a compiler generated
                    if (ca.Length == 0)
                    {
                        // System.Diagnostics.Debug.WriteLine($"TypeHelpers copy field {fi.Name}");
                        if (fi.FieldType.IsArray)       // need to do a deep copy
                        {
                            Array array1 = (Array)fi.GetValue(from);
                            Array array2 = Array.CreateInstance(array1.GetType().GetElementType(), array1.Length);
                            Array.Copy(array1, array2, array1.Length);
                            fi.SetValue(to, array2);
                        }
                        else
                            fi.SetValue(to, fi.GetValue(from));
                    }
                }
            }
        }


        /// <summary>
        /// Try and compare two instances - will compare values which are IComparable, in Dictionaries/Lists and normal items
        /// using IComparable is better than Equatable as its more widely supported
        /// </summary>

        public static List<string> ComparePropertiesFields(this Object left, Object right, BindingFlags bf = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                                                            bool properties = true, bool fields = true, bool throwit = true)
        {
            List<string> errlist = new List<string>();

            foreach (MemberInfo mi in right.GetType().GetMembers(bf))
            {
                if (mi.MemberType == MemberTypes.Property && properties)
                {
                }
                else if (mi.MemberType == MemberTypes.Field && fields)
                {
                    FieldInfo fi = mi as FieldInfo;
                    var ca = fi.GetCustomAttributes(typeof(CompilerGeneratedAttribute), false);     // ignore backing fields of properties by seeing if its a compiler generated
                    if (ca.Length != 0)
                        continue;
                }
                else
                    continue;

                dynamic vl = mi.GetValue(left);         // dynamic fetch left and right values
                dynamic vr = mi.GetValue(right);

                if ((object)vl == null)                 // case to object to allow structs to not except during the null/null check
                {
                    if ((object)vr != null)
                        errlist.Add(mi.Name);
                }
                else if ((object)vr == null)
                {
                    errlist.Add(mi.Name);
                }
                else
                {                                       // both not null
                    if (vl is IDictionary)
                    {
                        var d1 = (System.Collections.IDictionary)vl;
                        var d2 = (System.Collections.IDictionary)vr;

                        if (d1.Count == d2.Count)           // same number of keys..
                        {
                            foreach (System.Collections.DictionaryEntry kvp in d1)
                            {
                                bool notsame = false;

                                if (d2.Contains(kvp.Key))   // and therefore d2 must contain all d1's keys
                                {
                                    dynamic a1 = d1[kvp.Key];       // grab values
                                    dynamic a2 = d2[kvp.Key];

                                    if ((object)a1 == null)     // null/null check
                                    {
                                        notsame = (object)a2 != null;
                                    }
                                    else if ((object)a2 == null)
                                    {
                                        notsame = true;
                                    }
                                    else if (a1 is IComparable)
                                    {
                                        notsame = a1.CompareTo(a2) != 0;
                                    }
                                    else if (a1.GetType().IsClass)                             // if class go into it and check its fields
                                    {
                                        List<string> res = ComparePropertiesFields(a1, a2, bf, properties, fields, throwit);
                                        errlist.AddRange(res);
                                    }
                                    else
                                    {
                                        System.Diagnostics.Debug.WriteLine($"Type Compare Can't check {mi.Name}");
                                        if (throwit)
                                            throw new NotImplementedException($"Type Compare Can't check IDict Entry {mi.Name}");
                                    }
                                }
                                else
                                {
                                    notsame = true;
                                }

                                if (notsame)
                                {
                                    errlist.Add(mi.Name);
                                    break;
                                }
                            }
                        }
                        else
                        {
                            errlist.Add(mi.Name);
                        }
                    }
                    else if (IsEnumerable(vl.GetType()) && !(vl is string))
                    {
                        var e1 = (System.Collections.IList)vl;
                        var e2 = (System.Collections.IList)vr;

                        if (e1.Count == e2.Count)
                        {
                            for (int i = 0; i < e1.Count; i++)
                            {
                                dynamic a1 = e1[i];
                                dynamic a2 = e2[i];

                                bool notsame = false;

                                if ((object)a1 == null)     // null/null check
                                {
                                    notsame = (object)a2 != null;
                                }
                                else if ((object)a2 == null)
                                {
                                    notsame = true;
                                }
                                else if (a1 is IComparable)
                                {
                                    notsame = a1.CompareTo(a2) != 0;
                                }
                                else if (a1.GetType().IsClass)                             // if class go into it and check its fields
                                {
                                    List<string> res = ComparePropertiesFields(a1, a2, bf, properties, fields, throwit);
                                    errlist.AddRange(res);
                                }
                                else
                                {
                                    System.Diagnostics.Debug.WriteLine($"Type Compare Can't check {mi.Name}");
                                    if (throwit)
                                        throw new NotImplementedException($"Type Compare Can't check IEnum Entry {mi.Name}");
                                    break;
                                }

                                if (notsame)
                                {
                                    errlist.Add(mi.Name);
                                    break;
                                }
                            }
                        }
                        else
                            errlist.Add(mi.Name);
                    }
                    else
                    {
                        if (typeof(IComparable).IsAssignableFrom(vl.GetType()))     // if implementing IComparable
                        {
                            if (vl.CompareTo(vr) != 0)
                            {
                                System.Diagnostics.Debug.WriteLine($"{mi.Name} {vl.GetType().Name} failed compare {vl} vs {vr}");
                                errlist.Add(mi.Name);
                            }
                            else
                            {
                                //System.Diagnostics.Debug.WriteLine($"{mi.Name} {vl.GetType().Name} checked {vl} vs {vr}");
                            }
                        }
                        else if (vl.GetType().IsClass)                             // if class go into it and check its fields
                        {
                            List<string> res = ComparePropertiesFields(vl, vr, bf, properties, fields, throwit);
                            errlist.AddRange(res);
                        }
                        else
                        {
                            System.Diagnostics.Debug.WriteLine($"Type Compare Can't check {mi.Name}");
                            if (throwit)
                                throw new NotImplementedException($"Type Compare Can't check {mi.Name}");
                        }
                    }
                }
            }

            return errlist;
        }

        // is T the default of T?
        public static bool IsDefault<T>(this T value) where T : struct
        {
            bool isDefault = value.Equals(default(T));
            return isDefault;
        }

        /// <summary>
        /// Is type a dictionary
        /// </summary>
        /// <param name="type">type to check</param>
        /// <returns>true if dictionary</returns>
        public static bool IsDictionary(this Type type)
        {
            return typeof(System.Collections.IDictionary).IsAssignableFrom(type);
        }
        /// <summary>
        /// Is type a enumerable
        /// </summary>
        /// <param name="type">type to check</param>
        /// <returns>true if enumerable</returns>
        public static bool IsEnumerable(this Type type)
        {
            return typeof(System.Collections.IEnumerable).IsAssignableFrom(type);
        }

    }
}
