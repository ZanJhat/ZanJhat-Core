using System.Collections.Generic;
using Engine;
using Game;

namespace ZanJhat.Core
{
    // Nhận tín hiệu điện từ cả 6 mặt khối và chuyển tiếp sang SubsystemCommandBlockBehavior.OnPowerStateChanged.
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

        // NOTE: OnAdded/OnRemoved cố ý KHÔNG báo trạng thái điện. SubsystemElectricity xóa/tạo lại element mỗi khi chunk bị hủy/tải lại
        // hoặc khi đổi data khối (ApplyBlockSettings). Nếu OnRemoved đặt IsPowered=false và OnAdded (lúc kết nối chưa đủ) tính lại,
        // khối Impulse sẽ bị kích hoạt lại sau mỗi lần như vậy. Simulate() luôn được xếp lịch ngay sau khi element được thêm
        // nên là nơi duy nhất cập nhật trạng thái; khi khối bị phá, OnBlockRemoved sẽ xóa CommandBlockData.

        public override bool Simulate()
        {
            bool isPowered = CalculateHighInputsCount() > 0;
            m_subsystemCommandBlock?.OnPowerStateChanged(m_point, isPowered);
            return false;
        }
    }
}
