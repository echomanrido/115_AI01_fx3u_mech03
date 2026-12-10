using Fx3uMonitor.Automation;

namespace Fx3uMonitor.Tests;

public class Mech03ControllerTests
{
    private static bool[] CreateOriginInputs()
    {
        bool[] x = new bool[16];
        x[Mech03IoMap.X1_PusherBack_a0] = true;
        x[Mech03IoMap.X6_LiftTop_d0] = true;
        x[Mech03IoMap.X5_VacuumSwitch_ps1] = false;
        x[Mech03IoMap.X17_Ems_NC] = true; // NC 正常閉合
        return x;
    }

    private static DateTimeOffset CompleteHomingFromOrigin(Mech03Controller controller, bool[] x, DateTimeOffset startTime)
    {
        // 按下復歸按鈕
        var homingStart = new PanelInputs(MainMode.Homing, WorkSubMode.SingleCycle, StartResetPressed: true, EmsTriggered: false);
        var homingIdle = homingStart with { StartResetPressed = false };

        var snap = controller.Step(x, homingStart, startTime);
        Assert.Equal(MachineState.Homing_RetractPusher, snap.State);
        Assert.True(snap.DesiredY[Mech03IoMap.Y16_YellowLamp_YL]); // t=0.0s 亮

        // t=0.5s: 推料退回 -> 等待 3 秒，黃燈滅
        snap = controller.Step(x, homingIdle, startTime.AddMilliseconds(500));
        Assert.False(snap.DesiredY[Mech03IoMap.Y16_YellowLamp_YL]);

        // t=1.0s: 黃燈亮
        snap = controller.Step(x, homingIdle, startTime.AddMilliseconds(1000));
        Assert.True(snap.DesiredY[Mech03IoMap.Y16_YellowLamp_YL]);

        // t=2.5s: 尚未滿 3 秒，仍在復歸中
        snap = controller.Step(x, homingIdle, startTime.AddMilliseconds(2500));
        Assert.Equal(MachineState.Homing_WaitMinDuration, snap.State);

        // t=3.0s: 滿 3 秒且在原點 -> 進入待機狀態，綠燈亮、黃燈滅
        DateTimeOffset doneTime = startTime.AddSeconds(3);
        snap = controller.Step(x, homingIdle, doneTime);
        Assert.Equal(MachineState.Standby, snap.State);
        Assert.True(snap.DesiredY[Mech03IoMap.Y17_GreenLamp_GL]);
        Assert.False(snap.DesiredY[Mech03IoMap.Y16_YellowLamp_YL]);
        Assert.False(snap.DesiredY[Mech03IoMap.Y15_RedLamp_RL]);

        return doneTime.AddMilliseconds(100);
    }

    [Fact]
    public void Homing_WithPartHeldAndOffOrigin_ShouldExecuteAntiCollisionSequence()
    {
        var controller = new Mech03Controller();
        var t0 = new DateTimeOffset(2026, 12, 10, 10, 0, 0, TimeSpan.FromHours(8));

        // 模擬異常停機狀態：升降在下位、推料未退回、吸盤還吸著料件
        bool[] x = new bool[16];
        x[Mech03IoMap.X6_LiftTop_d0] = false;
        x[Mech03IoMap.X7_LiftBottom_d1] = true;
        x[Mech03IoMap.X1_PusherBack_a0] = false;
        x[Mech03IoMap.X0_PusherFront_a1] = true;
        x[Mech03IoMap.X5_VacuumSwitch_ps1] = true;

        var press = new PanelInputs(MainMode.Homing, WorkSubMode.SingleCycle, true, false);
        var idle = press with { StartResetPressed = false };

        // 步驟 1：先升至上位 (Y7 ON)
        var snap = controller.Step(x, press, t0);
        Assert.Equal(MachineState.Homing_LiftUp, snap.State);
        Assert.True(snap.DesiredY[Mech03IoMap.Y7_LiftMotor_R1]);

        // 到達上位 d0
        x[Mech03IoMap.X7_LiftBottom_d1] = false;
        x[Mech03IoMap.X6_LiftTop_d0] = true;
        snap = controller.Step(x, idle, t0.AddMilliseconds(400));
        Assert.Equal(MachineState.Homing_RetractPusher, snap.State);
        Assert.False(snap.DesiredY[Mech03IoMap.Y7_LiftMotor_R1]);
        Assert.False(snap.DesiredY[Mech03IoMap.Y0_PusherExtend_A]);

        // 步驟 2：推料缸退回 a0 -> 因吸盤有料 (X5=ON)，轉往 0° 排料 (Y3+Y4)
        x[Mech03IoMap.X0_PusherFront_a1] = false;
        x[Mech03IoMap.X1_PusherBack_a0] = true;
        snap = controller.Step(x, idle, t0.AddMilliseconds(800));
        Assert.Equal(MachineState.Homing_RotateToZero, snap.State);

        snap = controller.Step(x, idle, t0.AddMilliseconds(1000));
        Assert.True(snap.DesiredY[Mech03IoMap.Y3_RotaryPlus90_B1]);
        Assert.True(snap.DesiredY[Mech03IoMap.Y4_RotaryMinus90_B2]);
        Assert.False(snap.DesiredY[Mech03IoMap.Y2_AuxLock_Unused]);

        // 步驟 3：到達 0° (X2 b0) -> 放氣排料 (Y6 ON)
        x[Mech03IoMap.X2_RotaryZero_b0] = true;
        snap = controller.Step(x, idle, t0.AddMilliseconds(1300));
        Assert.Equal(MachineState.Homing_ReleasePart, snap.State);

        snap = controller.Step(x, idle, t0.AddMilliseconds(1400));
        Assert.True(snap.DesiredY[Mech03IoMap.Y6_VacuumRelease_CMinus]);

        // 真空解除 X5=OFF，並等待 0.5 秒滑落
        x[Mech03IoMap.X5_VacuumSwitch_ps1] = false;
        snap = controller.Step(x, idle, t0.AddMilliseconds(1600));
        Assert.Equal(MachineState.Homing_ReleasePart, snap.State);

        snap = controller.Step(x, idle, t0.AddMilliseconds(2100));
        Assert.Equal(MachineState.Homing_WaitMinDuration, snap.State);
        Assert.False(snap.DesiredY[Mech03IoMap.Y6_VacuumRelease_CMinus]);

        // 滿 3 秒後轉 Standby
        snap = controller.Step(x, idle, t0.AddSeconds(3));
        Assert.Equal(MachineState.Standby, snap.State);
        Assert.True(snap.DesiredY[Mech03IoMap.Y17_GreenLamp_GL]);
    }

    [Theory]
    [InlineData(false)]  // 1 次脈衝 -> 開口朝左 +90° (Y3 ON, Y4 OFF, X3 b1)
    [InlineData(true)]   // 2 次脈衝 -> 開口朝右 -90° (Y3 OFF, Y4 ON, X4 b2)
    public void SingleCycle_ShouldExecuteAllStepsAndReturnToStandby(bool twoPulsesOnX10)
    {
        bool expectPlus90 = !twoPulsesOnX10;
        var controller = new Mech03Controller();
        var x = CreateOriginInputs();
        var t = new DateTimeOffset(2026, 12, 10, 10, 0, 0, TimeSpan.FromHours(8));

        t = CompleteHomingFromOrigin(controller, x, t);

        var startWork = new PanelInputs(MainMode.Work, WorkSubMode.SingleCycle, true, false);
        var idleWork = startWork with { StartResetPressed = false };

        // 啟動 -> S1 推料伸出
        var snap = controller.Step(x, startWork, t);
        Assert.Equal(MachineState.Work_S1_PushOut, snap.State);
        Assert.True(snap.DesiredY[Mech03IoMap.Y15_RedLamp_RL]);
        Assert.False(snap.DesiredY[Mech03IoMap.Y17_GreenLamp_GL]);

        // S1 推料途中模擬 X10 觸發 1 次或 2 次脈衝
        x[Mech03IoMap.X1_PusherBack_a0] = false;
        x[Mech03IoMap.X10_PartDirSensor_s1] = true; // 第 1 次上升緣
        snap = controller.Step(x, idleWork, t = t.AddMilliseconds(40));
        Assert.True(snap.DesiredY[Mech03IoMap.Y0_PusherExtend_A]);

        if (twoPulsesOnX10)
        {
            x[Mech03IoMap.X10_PartDirSensor_s1] = false; // 經過凹槽空隙
            controller.Step(x, idleWork, t = t.AddMilliseconds(40));
            x[Mech03IoMap.X10_PartDirSensor_s1] = true;  // 第 2 次上升緣
            controller.Step(x, idleWork, t = t.AddMilliseconds(40));
        }

        // 到達前端點 X0=ON，不多等直接進入 S2
        x[Mech03IoMap.X10_PartDirSensor_s1] = false;
        x[Mech03IoMap.X0_PusherFront_a1] = true;
        snap = controller.Step(x, idleWork, t = t.AddMilliseconds(40));
        Assert.Equal(MachineState.Work_S2_RotateToPick, snap.State);

        // S2 依 X10 次數選擇 +90° (Y3) 或 -90° (Y4)，並產生明顯方向判別 Log
        snap = controller.Step(x, idleWork, t = t.AddMilliseconds(40));
        Assert.Equal(expectPlus90, snap.DesiredY[Mech03IoMap.Y3_RotaryPlus90_B1]);
        Assert.Equal(!expectPlus90, snap.DesiredY[Mech03IoMap.Y4_RotaryMinus90_B2]);
        Assert.NotNull(snap.DirectionDecisionLog);
        Assert.Contains("開口方向判別", snap.DirectionDecisionLog);

        // 旋轉到位 -> S3 升降下降
        x[Mech03IoMap.X3_RotaryPlus90_b1] = expectPlus90;
        x[Mech03IoMap.X4_RotaryMinus90_b2] = !expectPlus90;
        snap = controller.Step(x, idleWork, t = t.AddMilliseconds(200));
        Assert.Equal(MachineState.Work_S3_LiftDown, snap.State);

        // S3 輸出 Y7 ON
        x[Mech03IoMap.X6_LiftTop_d0] = false;
        snap = controller.Step(x, idleWork, t = t.AddMilliseconds(200));
        Assert.True(snap.DesiredY[Mech03IoMap.Y7_LiftMotor_R1]);

        // 下端點到位 X7=ON -> S4 真空吸料
        x[Mech03IoMap.X7_LiftBottom_d1] = true;
        snap = controller.Step(x, idleWork, t = t.AddMilliseconds(200));
        Assert.Equal(MachineState.Work_S4_VacuumPick, snap.State);
        Assert.False(snap.DesiredY[Mech03IoMap.Y7_LiftMotor_R1]);

        // S4 輸出 Y5 ON
        snap = controller.Step(x, idleWork, t = t.AddMilliseconds(200));
        Assert.True(snap.DesiredY[Mech03IoMap.Y5_VacuumSuction_CPlus]);

        // 吸料確認 X5=ON -> S5 升降上升 + 推料退回
        x[Mech03IoMap.X5_VacuumSwitch_ps1] = true;
        snap = controller.Step(x, idleWork, t = t.AddMilliseconds(200));
        Assert.Equal(MachineState.Work_S5_LiftUpAndRetract, snap.State);
        Assert.False(snap.DesiredY[Mech03IoMap.Y5_VacuumSuction_CPlus]);

        // S5 執行中：Y0=OFF、Y7=ON
        snap = controller.Step(x, idleWork, t = t.AddMilliseconds(200));
        Assert.False(snap.DesiredY[Mech03IoMap.Y0_PusherExtend_A]);
        Assert.True(snap.DesiredY[Mech03IoMap.Y7_LiftMotor_R1]);

        // 上位 d0 與後位 a0 皆到位 -> S6 轉至 0° (Y3+Y4)
        x[Mech03IoMap.X7_LiftBottom_d1] = false;
        x[Mech03IoMap.X6_LiftTop_d0] = true;
        x[Mech03IoMap.X0_PusherFront_a1] = false;
        x[Mech03IoMap.X1_PusherBack_a0] = true;
        snap = controller.Step(x, idleWork, t = t.AddMilliseconds(200));
        Assert.Equal(MachineState.Work_S6_RotateToZero, snap.State);

        // S6 驗證 Y3 & Y4 同時啟動，Y2 為 OFF
        snap = controller.Step(x, idleWork, t = t.AddMilliseconds(200));
        Assert.True(snap.DesiredY[Mech03IoMap.Y3_RotaryPlus90_B1]);
        Assert.True(snap.DesiredY[Mech03IoMap.Y4_RotaryMinus90_B2]);
        Assert.False(snap.DesiredY[Mech03IoMap.Y2_AuxLock_Unused]);

        // 0° 到位 X2=ON -> S7 放氣排料
        x[Mech03IoMap.X3_RotaryPlus90_b1] = false;
        x[Mech03IoMap.X4_RotaryMinus90_b2] = false;
        x[Mech03IoMap.X2_RotaryZero_b0] = true;
        snap = controller.Step(x, idleWork, t = t.AddMilliseconds(200));
        Assert.Equal(MachineState.Work_S7_ReleasePart, snap.State);

        // S7 輸出 Y6 ON
        snap = controller.Step(x, idleWork, t = t.AddMilliseconds(200));
        Assert.True(snap.DesiredY[Mech03IoMap.Y6_VacuumRelease_CMinus]);

        // 真空解除 X5=OFF + 延時 0.5s -> 回到待機狀態
        x[Mech03IoMap.X5_VacuumSwitch_ps1] = false;
        snap = controller.Step(x, idleWork, t = t.AddMilliseconds(200));
        Assert.Equal(MachineState.Work_S7_ReleasePart, snap.State);

        snap = controller.Step(x, idleWork, t = t.AddMilliseconds(500));
        Assert.Equal(MachineState.Standby, snap.State);
        Assert.Equal(1, snap.CompletedCycles);
        Assert.True(snap.DesiredY[Mech03IoMap.Y17_GreenLamp_GL]);
        Assert.False(snap.DesiredY[Mech03IoMap.Y15_RedLamp_RL]);
    }

    [Fact]
    public void ContinuousCycle_ShouldRun4CyclesAndIgnoreModeSwitchMidRun()
    {
        var controller = new Mech03Controller();
        var x = CreateOriginInputs();
        var t = new DateTimeOffset(2026, 12, 10, 10, 0, 0, TimeSpan.FromHours(8));

        t = CompleteHomingFromOrigin(controller, x, t);

        // 以連續循環啟動
        var startCont = new PanelInputs(MainMode.Work, WorkSubMode.ContinuousCycle, true, false);
        controller.Step(x, startCont, t);

        // 運轉中途故意把開關切換為 SingleCycle，應無效仍須跑滿 4 件
        var switchedPanel = new PanelInputs(MainMode.Work, WorkSubMode.SingleCycle, false, false);

        for (int cycle = 1; cycle <= 4; cycle++)
        {
            // S1 推料途中模擬 X10 1 次或 2 次脈衝，到達 X0 立即進入 S2
            bool twoPulses = (cycle % 2 == 0);
            x[Mech03IoMap.X1_PusherBack_a0] = false;
            x[Mech03IoMap.X10_PartDirSensor_s1] = true;
            controller.Step(x, switchedPanel, t = t.AddMilliseconds(40));
            if (twoPulses)
            {
                x[Mech03IoMap.X10_PartDirSensor_s1] = false;
                controller.Step(x, switchedPanel, t = t.AddMilliseconds(40));
                x[Mech03IoMap.X10_PartDirSensor_s1] = true;
                controller.Step(x, switchedPanel, t = t.AddMilliseconds(40));
            }
            x[Mech03IoMap.X10_PartDirSensor_s1] = false;
            x[Mech03IoMap.X0_PusherFront_a1] = true;
            controller.Step(x, switchedPanel, t = t.AddMilliseconds(40));

            // S2 -> S3 (1次 -> +90° X3; 2次 -> -90° X4)
            bool expectPlus90 = !twoPulses;
            x[Mech03IoMap.X3_RotaryPlus90_b1] = expectPlus90;
            x[Mech03IoMap.X4_RotaryMinus90_b2] = !expectPlus90;
            controller.Step(x, switchedPanel, t = t.AddMilliseconds(100));

            // S3 -> S4
            x[Mech03IoMap.X6_LiftTop_d0] = false;
            x[Mech03IoMap.X7_LiftBottom_d1] = true;
            controller.Step(x, switchedPanel, t = t.AddMilliseconds(100));

            // S4 -> S5
            x[Mech03IoMap.X5_VacuumSwitch_ps1] = true;
            controller.Step(x, switchedPanel, t = t.AddMilliseconds(100));

            // S5 -> S6
            x[Mech03IoMap.X7_LiftBottom_d1] = false;
            x[Mech03IoMap.X6_LiftTop_d0] = true;
            x[Mech03IoMap.X0_PusherFront_a1] = false;
            x[Mech03IoMap.X1_PusherBack_a0] = true;
            controller.Step(x, switchedPanel, t = t.AddMilliseconds(100));

            // S6 -> S7
            x[Mech03IoMap.X2_RotaryZero_b0] = true;
            controller.Step(x, switchedPanel, t = t.AddMilliseconds(100));

            // S7 完成排料
            x[Mech03IoMap.X5_VacuumSwitch_ps1] = false;
            controller.Step(x, switchedPanel, t = t.AddMilliseconds(100));
            var endSnap = controller.Step(x, switchedPanel, t = t.AddMilliseconds(500));

            if (cycle < 4)
            {
                Assert.Equal(MachineState.Work_S1_PushOut, endSnap.State);
                Assert.Equal(cycle, endSnap.CompletedCycles);
            }
            else
            {
                Assert.Equal(MachineState.Standby, endSnap.State);
                Assert.Equal(4, endSnap.CompletedCycles);
                Assert.True(endSnap.DesiredY[Mech03IoMap.Y17_GreenLamp_GL]);
                Assert.False(endSnap.DesiredY[Mech03IoMap.Y15_RedLamp_RL]);
            }
        }
    }

    [Fact]
    public void StepTuningMode_ShouldPauseAfterEachStepUntilNextStartPulse()
    {
        var controller = new Mech03Controller();
        var x = CreateOriginInputs();
        var t = new DateTimeOffset(2026, 12, 10, 10, 0, 0, TimeSpan.FromHours(8));

        t = CompleteHomingFromOrigin(controller, x, t);

        var press = new PanelInputs(MainMode.Work, WorkSubMode.StepTuning, true, false);
        var idle = press with { StartResetPressed = false };

        // 按下啟動 -> S1
        var snap = controller.Step(x, press, t);
        Assert.Equal(MachineState.Work_S1_PushOut, snap.State);

        // S1 完成 -> 不多等，立即暫停在 Work_WaitNextStep 等待下一步 S2
        x[Mech03IoMap.X0_PusherFront_a1] = true;
        snap = controller.Step(x, idle, t = t.AddMilliseconds(40));
        Assert.Equal(MachineState.Work_WaitNextStep, snap.State);
        Assert.Equal(MachineState.Work_S2_RotateToPick, snap.NextStepAfterPause);

        // 沒按按鈕時應保持暫停，且推料 Y0 持續維持 ON
        snap = controller.Step(x, idle, t = t.AddMilliseconds(200));
        Assert.Equal(MachineState.Work_WaitNextStep, snap.State);
        Assert.True(snap.DesiredY[Mech03IoMap.Y0_PusherExtend_A]);

        // 再次按下 ST/RST 上升緣 -> 進入 S2
        snap = controller.Step(x, press, t = t.AddMilliseconds(200));
        Assert.Equal(MachineState.Work_S2_RotateToPick, snap.State);
    }

    [Fact]
    public void EmergencyStop_ShouldCutAllOutputsAndRequireHomingAfterRelease()
    {
        var controller = new Mech03Controller();
        var x = CreateOriginInputs();
        var t = new DateTimeOffset(2026, 12, 10, 10, 0, 0, TimeSpan.FromHours(8));

        t = CompleteHomingFromOrigin(controller, x, t);

        // 啟動進入 S1
        controller.Step(x, new PanelInputs(MainMode.Work, WorkSubMode.SingleCycle, true, false), t);

        // 觸發 EMS -> 全輸出斷電，ST/RST 無效
        var emsWithStart = new PanelInputs(MainMode.Work, WorkSubMode.SingleCycle, StartResetPressed: true, EmsTriggered: true);
        var snap = controller.Step(x, emsWithStart, t = t.AddMilliseconds(200));
        Assert.Equal(MachineState.EmergencyStop, snap.State);
        Assert.All(snap.DesiredY, y => Assert.False(y));

        // 解除 EMS -> 轉入 Uninitialized，直接按工作模式啟動應被拒絕
        snap = controller.Step(x, new PanelInputs(MainMode.Work, WorkSubMode.SingleCycle, false, false), t = t.AddMilliseconds(200));
        Assert.Equal(MachineState.Uninitialized, snap.State);
        Assert.True(snap.RequiresHoming);

        snap = controller.Step(x, new PanelInputs(MainMode.Work, WorkSubMode.SingleCycle, true, false), t = t.AddMilliseconds(200));
        Assert.Equal(MachineState.Uninitialized, snap.State);
    }

    [Fact]
    public void PanelInputsFromPlc_ShouldDecodeSwitchesAndNcEmsCorrectly()
    {
        bool[] x = new bool[16];
        x[Mech03IoMap.X13_Cos1_Mode] = true;          // 工作模式
        x[Mech03IoMap.X15_Cos2_Continuous] = true;    // 連續循環
        x[Mech03IoMap.X16_StartReset] = true;         // 按下 ST/RST
        x[Mech03IoMap.X17_Ems_NC] = false;            // NC 斷開 -> 急停觸發

        PanelInputs panel = PanelInputs.FromPlcInputs(x);
        Assert.Equal(MainMode.Work, panel.MainMode);
        Assert.Equal(WorkSubMode.ContinuousCycle, panel.WorkSubMode);
        Assert.True(panel.StartResetPressed);
        Assert.True(panel.EmsTriggered);
    }

    [Fact]
    public void HomingCompleted_ShouldStayInStandbyDespiteSingleSensorGlitchOrButtonBounce()
    {
        var controller = new Mech03Controller();
        var x = CreateOriginInputs();
        var t = new DateTimeOffset(2026, 12, 10, 10, 0, 0, TimeSpan.FromHours(8));

        t = CompleteHomingFromOrigin(controller, x, t);

        // 復歸完成後 0.2 秒內遇到按鈕彈跳，不應重頭再跑復歸
        var bounceHoming = new PanelInputs(MainMode.Homing, WorkSubMode.SingleCycle, StartResetPressed: true, EmsTriggered: false);
        var snap = controller.Step(x, bounceHoming, t = t.AddMilliseconds(200));
        Assert.Equal(MachineState.Standby, snap.State);

        // 待機時遇到單次感測器微震 (X1 瞬間變 OFF 1 次後恢復)，不應掉回未復歸
        var idle = bounceHoming with { StartResetPressed = false };
        x[Mech03IoMap.X1_PusherBack_a0] = false;
        snap = controller.Step(x, idle, t = t.AddMilliseconds(200));
        Assert.Equal(MachineState.Standby, snap.State);

        x[Mech03IoMap.X1_PusherBack_a0] = true;
        snap = controller.Step(x, idle, t = t.AddMilliseconds(200));
        Assert.Equal(MachineState.Standby, snap.State);
        Assert.True(snap.DesiredY[Mech03IoMap.Y17_GreenLamp_GL]);
    }

    [Fact]
    public void Homing_WhenLiftCamOvershootsX6SlightlyAfterMotorStop_ShouldStillReachH6Standby()
    {
        // 重現實體機台 Log：H1 偵測到 X6=1 停下 Y7，但 200ms 後因馬達慣性滑過 d0 導致 X6=0 (X7=0)
        var controller = new Mech03Controller();
        var t0 = new DateTimeOffset(2026, 12, 10, 11, 40, 0, TimeSpan.FromHours(8));

        bool[] x = new bool[16];
        x[Mech03IoMap.X1_PusherBack_a0] = true;
        x[Mech03IoMap.X6_LiftTop_d0] = false;
        x[Mech03IoMap.X7_LiftBottom_d1] = false;
        x[Mech03IoMap.X5_VacuumSwitch_ps1] = false;

        var press = new PanelInputs(MainMode.Homing, WorkSubMode.SingleCycle, true, false);
        var idle = press with { StartResetPressed = false };

        // H1 啟動升降馬達
        var snap = controller.Step(x, press, t0);
        Assert.Equal(MachineState.Homing_LiftUp, snap.State);
        Assert.True(snap.DesiredY[Mech03IoMap.Y7_LiftMotor_R1]);

        // 到達 X6=1，關閉 Y7 進入 H2
        x[Mech03IoMap.X6_LiftTop_d0] = true;
        snap = controller.Step(x, idle, t0.AddSeconds(2));
        Assert.Equal(MachineState.Homing_RetractPusher, snap.State);
        Assert.False(snap.DesiredY[Mech03IoMap.Y7_LiftMotor_R1]);

        // 200ms 後馬達慣性滑過 d0，X6 變成 0，但 X7 仍為 0
        x[Mech03IoMap.X6_LiftTop_d0] = false;
        snap = controller.Step(x, idle, t0.AddMilliseconds(2200));
        Assert.Equal(MachineState.Homing_WaitMinDuration, snap.State);

        // 等待期間經過多個週期 (即使 X6=0) 也不應跳回 H1，滿 3 秒後順利到達 H6 (Standby)
        for (int ms = 2400; ms <= 2800; ms += 200)
        {
            snap = controller.Step(x, idle, t0.AddMilliseconds(ms));
            Assert.Equal(MachineState.Homing_WaitMinDuration, snap.State);
        }

        snap = controller.Step(x, idle, t0.AddSeconds(3));
        Assert.Equal(MachineState.Standby, snap.State);
        Assert.True(snap.DesiredY[Mech03IoMap.Y17_GreenLamp_GL]);
        Assert.False(snap.DesiredY[Mech03IoMap.Y16_YellowLamp_YL]);
    }

    [Fact]
    public void S1ToS2_ShouldCountTwoX10PulsesDuringPushWithoutExtraDelay()
    {
        var controller = new Mech03Controller();
        var x = CreateOriginInputs();
        var t = new DateTimeOffset(2026, 12, 10, 13, 35, 0, TimeSpan.FromHours(8));

        t = CompleteHomingFromOrigin(controller, x, t);

        var startWork = new PanelInputs(MainMode.Work, WorkSubMode.SingleCycle, true, false);
        var idleWork = startWork with { StartResetPressed = false };
        controller.Step(x, startWork, t);

        // 推料途中：第 1 次亮 -> 凹槽滅 -> 第 2 次亮 -> 離開滅
        x[Mech03IoMap.X1_PusherBack_a0] = false;
        x[Mech03IoMap.X10_PartDirSensor_s1] = true;
        controller.Step(x, idleWork, t = t.AddMilliseconds(30));

        x[Mech03IoMap.X10_PartDirSensor_s1] = false;
        controller.Step(x, idleWork, t = t.AddMilliseconds(30));

        x[Mech03IoMap.X10_PartDirSensor_s1] = true;
        controller.Step(x, idleWork, t = t.AddMilliseconds(30));

        x[Mech03IoMap.X10_PartDirSensor_s1] = false;
        x[Mech03IoMap.X0_PusherFront_a1] = true;
        var snap = controller.Step(x, idleWork, t = t.AddMilliseconds(30));
        Assert.Equal(MachineState.Work_S2_RotateToPick, snap.State);

        // S2 判定偵測到 2 次 -> 開口朝右 (-90°, Y4=ON)
        snap = controller.Step(x, idleWork, t = t.AddMilliseconds(30));
        Assert.False(snap.DesiredY[Mech03IoMap.Y3_RotaryPlus90_B1]);
        Assert.True(snap.DesiredY[Mech03IoMap.Y4_RotaryMinus90_B2]);
        Assert.NotNull(snap.DirectionDecisionLog);
        Assert.Contains("2 次", snap.DirectionDecisionLog);
        Assert.Contains("開口朝右", snap.DirectionDecisionLog);
    }
}
