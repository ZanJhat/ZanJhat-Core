using System.Collections.Generic;
using Engine;
using Game;

namespace ZanJhat.Core
{
    /// <summary>
    /// Phần tử điện của Command Block: nhận tín hiệu điện (Electric) từ cả 6 mặt khối
    /// và chuyển tiếp trạng thái cấp nguồn về <see cref="SubsystemCommandBlockBehavior" />.
    /// </summary>
    public class CommandBlockElectricElement : ElectricElement
    {
        private readonly Point3 m_point;
        private readonly SubsystemCommandBlockBehavior m_subsystemCommandBlock;

        public CommandBlockElectricElement(SubsystemElectricity subsystemElectricity, Point3 point)
            : base(
                subsystemElectricity,
                new List<CellFace>
                {
                    new(point.X, point.Y, point.Z, 0),
                    new(point.X, point.Y, point.Z, 1),
                    new(point.X, point.Y, point.Z, 2),
                    new(point.X, point.Y, point.Z, 3),
                    new(point.X, point.Y, point.Z, 4),
                    new(point.X, point.Y, point.Z, 5)
                })
        {
            m_point = point;
            m_subsystemCommandBlock = SubsystemElectricity.Project.FindSubsystem<SubsystemCommandBlockBehavior>(true);
        }

        public override void OnAdded()
        {
            bool isPowered = CalculateHighInputsCount() > 0;
            m_subsystemCommandBlock?.OnPowerStateChanged(m_point, isPowered);
        }

        public override void OnRemoved()
        {
            m_subsystemCommandBlock?.OnPowerStateChanged(m_point, false);
        }

        public override bool Simulate()
        {
            bool isPowered = CalculateHighInputsCount() > 0;
            m_subsystemCommandBlock?.OnPowerStateChanged(m_point, isPowered);
            return false;
        }
    }
}
