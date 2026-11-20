using System;
using System.Collections.Generic;

namespace InsideBarMachineLearning.Core.Features
{
    /// <summary>表示与 feature-schema-v2 固定顺序一致的不可变特征向量。</summary>
    public sealed class FeatureVector
    {
        private readonly double[] _values;

        /// <summary>创建固定长度特征向量。</summary>
        /// <param name="values">按 FeatureSchema 顺序排列的特征值。</param>
        public FeatureVector(double[] values)
        {
            if (values == null)
                throw new ArgumentNullException(nameof(values));
            if (values.Length != FeatureSchema.Count)
                throw new ArgumentException("Feature vector length does not match the schema.", nameof(values));

            _values = (double[])values.Clone();
        }

        /// <summary>特征模式版本。</summary>
        public string SchemaVersion
        {
            get { return FeatureSchema.Version; }
        }

        /// <summary>按固定顺序返回只读特征值。</summary>
        public IReadOnlyList<double> Values
        {
            get { return Array.AsReadOnly(_values); }
        }

        /// <summary>按索引读取特征值。</summary>
        /// <param name="index">FeatureSchema 中的字段索引。</param>
        /// <returns>对应特征值。</returns>
        public double this[int index]
        {
            get { return _values[index]; }
        }
    }
}
