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
        var homingStart = new PanelInputs(MainMode.Homing, WorkSubMode.SingleCycle, StartResetPressed: true, EmsTriggered: false);
        var homingIdle = homingStart with { StartResetPressed = false };

        // 步序 23 (因 X6 已 ON，同週期即推進至步序 24)，t=0.0s 黃燈亮
        var snap = controller.Step(x, homingStart, startTime);
        Assert.Equal(MachineState.Step24_HomingReleaseAndWaitT1, snap.State);
        Assert.True(snap.DesiredY[Mech03IoMap.Y16_YellowLamp_YL]);

        // t=0.5s: 黃燈滅
        snap = controller.Step(x, homingIdle, startTime.AddMilliseconds(500));
        Assert.False(snap.DesiredY[Mech03IoMap.Y16_YellowLamp_YL]);

        // t=1.0s: 黃燈亮
        snap = controller.Step(x, homingIdle, startTime.AddMilliseconds(1000));
        Assert.True(snap.DesiredY[Mech03IoMap.Y16_YellowLamp_YL]);

        // t=3.0s: T1 滿 3 秒 -> 步序 25 (綠燈亮、黃燈滅)
        DateTimeOffset doneTime = startTime.AddSeconds(3);
        snap = controller.Step(x, homingIdle, doneTime);
        Assert.Equal(MachineState.Step25_HomingComplete, snap.State);
        Assert.True(snap.DesiredY[Mech03IoMap.Y17_GreenLamp_GL]);
        Assert.False(snap.DesiredY[Mech03IoMap.Y16_YellowLamp_YL]);

        // 下一週期自動轉入步序 1 (待機)
        snap = controller.Step(x, homingIdle, doneTime.AddMilliseconds(50));
        Assert.Equal(MachineState.Step01_Standby, snap.State);
        Assert.True(snap.DesiredY[Mech03IoMap.Y17_GreenLamp_GL]);

        return doneTime.AddMilliseconds(100);
    }

    [Fact]
    public void Homing_Step23To25_WithPartHeldAndLiftDown_ShouldReleaseAndFinishAfter3Seconds()
    {
        var controller = new Mech03Controller();
        var t0 = new DateTimeOffset(2026, 12, 10, 14, 0, 0, TimeSpan.FromHours(8));

        bool[] x = new bool[16];
        x[Mech03IoMap.X6_LiftTop_d0] = false;
        x[Mech03IoMap.X7_LiftBottom_d1] = true;
        x[Mech03IoMap.X1_PusherBack_a0] = false;
        x[Mech03IoMap.X5_VacuumSwitch_ps1] = true;

        var press = new PanelInputs(MainMode.Homing, WorkSubMode.SingleCycle, true, false);
        var idle = press with { StartResetPressed = false };

        // 步序 23：升降馬達 R1 上升 (Y7 ON)
        var snap = controller.Step(x, press, t0);
        Assert.Equal(MachineState.Step23_HomingLiftUp, snap.State);
        Assert.True(snap.DesiredY[Mech03IoMap.Y7_LiftMotor_R1]);
        Assert.False(snap.DesiredY[Mech03IoMap.Y0_PusherExtend_A]);

        // 到達上位 d0 -> 步序 24 (吸盤放 C-)
        x[Mech03IoMap.X7_LiftBottom_d1] = false;
        x[Mech03IoMap.X6_LiftTop_d0] = true;
        snap = controller.Step(x, idle, t0.AddMilliseconds(500));
        Assert.Equal(MachineState.Step24_HomingReleaseAndWaitT1, snap.State);
        Assert.False(snap.DesiredY[Mech03IoMap.Y7_LiftMotor_R1]);

        // 步序 24：開啟 Y6 放氣
        snap = controller.Step(x, idle, t0.AddMilliseconds(800));
        Assert.True(snap.DesiredY[Mech03IoMap.Y6_VacuumRelease_CMinus]);

        // 放氣完成 (/PS1) 且推料缸退回 (a0)，即使馬達慣性滑過 X6=0 仍應順利完成 T1
        x[Mech03IoMap.X6_LiftTop_d0] = false;
        x[Mech03IoMap.X5_VacuumSwitch_ps1] = false;
        x[Mech03IoMap.X1_PusherBack_a0] = true;

        snap = controller.Step(x, idle, t0.AddMilliseconds(2500));
        Assert.Equal(MachineState.Step24_HomingReleaseAndWaitT1, snap.State);

        // 滿 3 秒 -> 步序 25 -> 步序 1
        snap = controller.Step(x, idle, t0.AddSeconds(3));
        Assert.Equal(MachineState.Step25_HomingComplete, snap.State);
        Assert.True(snap.DesiredY[Mech03IoMap.Y17_GreenLamp_GL]);

        snap = controller.Step(x, idle, t0.AddMilliseconds(3100));
        Assert.Equal(MachineState.Step01_Standby, snap.State);
    }

    [Theory]
    [InlineData(false)] // k=1 (凹槽在右) -> 步序 4' (+90°, Y3 ON, b1 X3)
    [InlineData(true)]  // k=2 (凹槽在左) -> 步序 4  (-90°, Y4 ON, b2 X4)
    public void SingleCycle_OfficialSteps1To13_ShouldFollowSfcDiagram(bool twoPulsesGrooveLeft)
    {
        var controller = new Mech03Controller();
        var x = CreateOriginInputs();
        var t = new DateTimeOffset(2026, 12, 10, 14, 0, 0, TimeSpan.FromHours(8));

        t = CompleteHomingFromOrigin(controller, x, t);

        var startWork = new PanelInputs(MainMode.Work, WorkSubMode.SingleCycle, true, false);
        var idleWork = startWork with { StartResetPressed = false };

        // 步序 1 -> 步序 2 (推出工件 A / RL 亮 / GL 滅)
        var snap = controller.Step(x, startWork, t);
        Assert.Equal(MachineState.Step02_PushAndCountK, snap.State);
        Assert.True(snap.DesiredY[Mech03IoMap.Y0_PusherExtend_A]);
        Assert.True(snap.DesiredY[Mech03IoMap.Y15_RedLamp_RL]);
        Assert.False(snap.DesiredY[Mech03IoMap.Y17_GreenLamp_GL]);

        // 推料途中模擬 s1 (X10) 觸發 1 次或 2 次
        x[Mech03IoMap.X1_PusherBack_a0] = false;
        x[Mech03IoMap.X10_PartDirSensor_s1] = true;
        controller.Step(x, idleWork, t = t.AddMilliseconds(40));
        if (twoPulsesGrooveLeft)
        {
            x[Mech03IoMap.X10_PartDirSensor_s1] = false;
            controller.Step(x, idleWork, t = t.AddMilliseconds(40));
            x[Mech03IoMap.X10_PartDirSensor_s1] = true;
            controller.Step(x, idleWork, t = t.AddMilliseconds(40));
        }

        // a1 到位 -> 步序 3 (方向判別)
        x[Mech03IoMap.X10_PartDirSensor_s1] = false;
        x[Mech03IoMap.X0_PusherFront_a1] = true;
        snap = controller.Step(x, idleWork, t = t.AddMilliseconds(40));
        Assert.Equal(MachineState.Step03_JudgeDirection, snap.State);

        // 步序 3 -> 步序 4 (-90°) 或 步序 4' (+90°)
        snap = controller.Step(x, idleWork, t = t.AddMilliseconds(40));
        Assert.NotNull(snap.DirectionDecisionLog);
        Assert.Equal(twoPulsesGrooveLeft ? MachineState.Step04_RotateMinus90 : MachineState.Step04Prime_RotatePlus90, snap.State);

        // 步序 4/4' 輸出 Y4/Y3
        snap = controller.Step(x, idleWork, t = t.AddMilliseconds(40));
        Assert.Equal(!twoPulsesGrooveLeft, snap.DesiredY[Mech03IoMap.Y3_RotaryPlus90_B1]);
        Assert.Equal(twoPulsesGrooveLeft, snap.DesiredY[Mech03IoMap.Y4_RotaryMinus90_B2]);

        // b2 / b1 到位 -> 步序 5 (升降下降)
        x[Mech03IoMap.X4_RotaryMinus90_b2] = twoPulsesGrooveLeft;
        x[Mech03IoMap.X3_RotaryPlus90_b1] = !twoPulsesGrooveLeft;
        snap = controller.Step(x, idleWork, t = t.AddMilliseconds(40));
        Assert.Equal(MachineState.Step05_LiftDownToPick, snap.State);

        // d1 到位 -> 步序 6 (單一循環不暫停)
        x[Mech03IoMap.X6_LiftTop_d0] = false;
        x[Mech03IoMap.X7_LiftBottom_d1] = true;
        snap = controller.Step(x, idleWork, t = t.AddMilliseconds(40));
        Assert.Equal(MachineState.Step06_VacuumSuction, snap.State);

        // ps1 到位 -> 步序 7 (推料缸後退)
        x[Mech03IoMap.X5_VacuumSwitch_ps1] = true;
        snap = controller.Step(x, idleWork, t = t.AddMilliseconds(40));
        Assert.Equal(MachineState.Step07_PusherRetract, snap.State);

        // a0 到位 -> 步序 8 (升降上升)
        x[Mech03IoMap.X0_PusherFront_a1] = false;
        x[Mech03IoMap.X1_PusherBack_a0] = true;
        snap = controller.Step(x, idleWork, t = t.AddMilliseconds(40));
        Assert.Equal(MachineState.Step08_LiftUpWithPart, snap.State);

        // d0 到位 -> 步序 9 (迴轉 0°: Y3+Y4)
        x[Mech03IoMap.X7_LiftBottom_d1] = false;
        x[Mech03IoMap.X6_LiftTop_d0] = true;
        snap = controller.Step(x, idleWork, t = t.AddMilliseconds(40));
        Assert.Equal(MachineState.Step09_RotateToZero, snap.State);

        snap = controller.Step(x, idleWork, t = t.AddMilliseconds(40));
        Assert.True(snap.DesiredY[Mech03IoMap.Y3_RotaryPlus90_B1]);
        Assert.True(snap.DesiredY[Mech03IoMap.Y4_RotaryMinus90_B2]);

        // b0 到位 -> 步序 10 (升降下降排料)
        x[Mech03IoMap.X2_RotaryZero_b0] = true;
        snap = controller.Step(x, idleWork, t = t.AddMilliseconds(40));
        Assert.Equal(MachineState.Step10_LiftDownToDrop, snap.State);

        // d1 到位 -> 步序 11 (吸盤放 C-)
        x[Mech03IoMap.X6_LiftTop_d0] = false;
        x[Mech03IoMap.X7_LiftBottom_d1] = true;
        snap = controller.Step(x, idleWork, t = t.AddMilliseconds(40));
        Assert.Equal(MachineState.Step11_VacuumRelease, snap.State);

        // /PS1 -> 步序 12 (升降上升)
        x[Mech03IoMap.X5_VacuumSwitch_ps1] = false;
        snap = controller.Step(x, idleWork, t = t.AddMilliseconds(40));
        Assert.Equal(MachineState.Step12_LiftUpAfterDrop, snap.State);

        // d0 到位 -> 步序 13 (模式判別)
        x[Mech03IoMap.X7_LiftBottom_d1] = false;
        x[Mech03IoMap.X6_LiftTop_d0] = true;
        snap = controller.Step(x, idleWork, t = t.AddMilliseconds(40));
        Assert.Equal(MachineState.Step13_ModeJudgeAndClear, snap.State);

        // 步序 13 -> 回到步序 1 待機 (GL 亮、RL 滅)
        snap = controller.Step(x, idleWork, t = t.AddMilliseconds(40));
        Assert.Equal(MachineState.Step01_Standby, snap.State);
        Assert.Equal(1, snap.CompletedCycles);
        Assert.True(snap.DesiredY[Mech03IoMap.Y17_GreenLamp_GL]);
        Assert.False(snap.DesiredY[Mech03IoMap.Y15_RedLamp_RL]);
    }

    [Fact]
    public void StepTuningMode_ShouldPauseAtOfficialHashPoints5And10()
    {
        var controller = new Mech03Controller();
        var x = CreateOriginInputs();
        var t = new DateTimeOffset(2026, 12, 10, 14, 0, 0, TimeSpan.FromHours(8));

        t = CompleteHomingFromOrigin(controller, x, t);

        var press = new PanelInputs(MainMode.Work, WorkSubMode.StepTuning, true, false);
        var idle = press with { StartResetPressed = false };

        // 啟動 -> 2 -> 3 -> 4' -> 5
        controller.Step(x, press, t);
        x[Mech03IoMap.X1_PusherBack_a0] = false;
        x[Mech03IoMap.X0_PusherFront_a1] = true;
        controller.Step(x, idle, t = t.AddMilliseconds(40)); // -> 3
        controller.Step(x, idle, t = t.AddMilliseconds(40)); // -> 4'
        x[Mech03IoMap.X3_RotaryPlus90_b1] = true;
        controller.Step(x, idle, t = t.AddMilliseconds(40)); // -> 5

        // 步序 5 完成 (d1=ON) -> 應停在調機暫停點 #1 (Step05_TuningPause)
        x[Mech03IoMap.X6_LiftTop_d0] = false;
        x[Mech03IoMap.X7_LiftBottom_d1] = true;
        var snap = controller.Step(x, idle, t = t.AddMilliseconds(40));
        Assert.Equal(MachineState.Step05_TuningPause, snap.State);

        // 再按 ST/RST -> 進入步序 6
        snap = controller.Step(x, press, t = t.AddMilliseconds(40));
        Assert.Equal(MachineState.Step06_VacuumSuction, snap.State);

        // 6 -> 7 -> 8 -> 9 -> 10
        x[Mech03IoMap.X5_VacuumSwitch_ps1] = true;
        controller.Step(x, idle, t = t.AddMilliseconds(40)); // -> 7
        x[Mech03IoMap.X0_PusherFront_a1] = false;
        x[Mech03IoMap.X1_PusherBack_a0] = true;
        controller.Step(x, idle, t = t.AddMilliseconds(40)); // -> 8
        x[Mech03IoMap.X7_LiftBottom_d1] = false;
        x[Mech03IoMap.X6_LiftTop_d0] = true;
        controller.Step(x, idle, t = t.AddMilliseconds(40)); // -> 9
        x[Mech03IoMap.X2_RotaryZero_b0] = true;
        controller.Step(x, idle, t = t.AddMilliseconds(40)); // -> 10

        // 步序 10 完成 (d1=ON) -> 應停在調機暫停點 #2 (Step10_TuningPause)
        x[Mech03IoMap.X6_LiftTop_d0] = false;
        x[Mech03IoMap.X7_LiftBottom_d1] = true;
        snap = controller.Step(x, idle, t = t.AddMilliseconds(40));
        Assert.Equal(MachineState.Step10_TuningPause, snap.State);

        // 再按 ST/RST -> 進入步序 11
        snap = controller.Step(x, press, t = t.AddMilliseconds(40));
        Assert.Equal(MachineState.Step11_VacuumRelease, snap.State);
    }

    [Fact]
    public void ContinuousCycle_ShouldLoopStep13ToStep2Until4PartsCompleted()
    {
        var controller = new Mech03Controller();
        var x = CreateOriginInputs();
        var t = new DateTimeOffset(2026, 12, 10, 14, 0, 0, TimeSpan.FromHours(8));

        t = CompleteHomingFromOrigin(controller, x, t);

        var startCont = new PanelInputs(MainMode.Work, WorkSubMode.ContinuousCycle, true, false);
        var switched = new PanelInputs(MainMode.Work, WorkSubMode.SingleCycle, false, false);
        controller.Step(x, startCont, t);

        for (int cycle = 1; cycle <= 4; cycle++)
        {
            x[Mech03IoMap.X1_PusherBack_a0] = false;
            x[Mech03IoMap.X0_PusherFront_a1] = true;
            controller.Step(x, switched, t = t.AddMilliseconds(40)); // -> 3
            controller.Step(x, switched, t = t.AddMilliseconds(40)); // -> 4'
            x[Mech03IoMap.X3_RotaryPlus90_b1] = true;
            controller.Step(x, switched, t = t.AddMilliseconds(40)); // -> 5
            x[Mech03IoMap.X6_LiftTop_d0] = false;
            x[Mech03IoMap.X7_LiftBottom_d1] = true;
            controller.Step(x, switched, t = t.AddMilliseconds(40)); // -> 6
            x[Mech03IoMap.X5_VacuumSwitch_ps1] = true;
            controller.Step(x, switched, t = t.AddMilliseconds(40)); // -> 7
            x[Mech03IoMap.X0_PusherFront_a1] = false;
            x[Mech03IoMap.X1_PusherBack_a0] = true;
            controller.Step(x, switched, t = t.AddMilliseconds(40)); // -> 8
            x[Mech03IoMap.X7_LiftBottom_d1] = false;
            x[Mech03IoMap.X6_LiftTop_d0] = true;
            controller.Step(x, switched, t = t.AddMilliseconds(40)); // -> 9
            x[Mech03IoMap.X2_RotaryZero_b0] = true;
            controller.Step(x, switched, t = t.AddMilliseconds(40)); // -> 10
            x[Mech03IoMap.X6_LiftTop_d0] = false;
            x[Mech03IoMap.X7_LiftBottom_d1] = true;
            controller.Step(x, switched, t = t.AddMilliseconds(40)); // -> 11
            x[Mech03IoMap.X5_VacuumSwitch_ps1] = false;
            controller.Step(x, switched, t = t.AddMilliseconds(40)); // -> 12
            x[Mech03IoMap.X7_LiftBottom_d1] = false;
            x[Mech03IoMap.X6_LiftTop_d0] = true;
            controller.Step(x, switched, t = t.AddMilliseconds(40)); // -> 13

            var snap = controller.Step(x, switched, t = t.AddMilliseconds(40));
            if (cycle < 4)
            {
                Assert.Equal(MachineState.Step02_PushAndCountK, snap.State);
                Assert.Equal(cycle, snap.CompletedCycles);
            }
            else
            {
                Assert.Equal(MachineState.Step01_Standby, snap.State);
                Assert.Equal(4, snap.CompletedCycles);
            }
        }
    }

    [Fact]
    public void EmergencyStop_Step22_ShouldCutOutputsAndTransitionToStep23OnHomingStart()
    {
        var controller = new Mech03Controller();
        var x = CreateOriginInputs();
        var t = new DateTimeOffset(2026, 12, 10, 14, 0, 0, TimeSpan.FromHours(8));

        t = CompleteHomingFromOrigin(controller, x, t);
        controller.Step(x, new PanelInputs(MainMode.Work, WorkSubMode.SingleCycle, true, false), t);

        // 觸發 EMS -> 步序 22 全斷電
        var snap = controller.Step(x, new PanelInputs(MainMode.Work, WorkSubMode.SingleCycle, true, true), t = t.AddMilliseconds(50));
        Assert.Equal(MachineState.Step22_EmergencyStop, snap.State);
        Assert.All(snap.DesiredY, y => Assert.False(y));

        // 解除 EMS 但仍在工作模式按啟動 -> 應留在步序 22
        snap = controller.Step(x, new PanelInputs(MainMode.Work, WorkSubMode.SingleCycle, false, false), t = t.AddMilliseconds(50));
        Assert.Equal(MachineState.Step22_EmergencyStop, snap.State);

        // 切至復歸模式按 ST/RST -> 進入步序 23 (若 X6=OFF 停在 23，若 X6=ON 推進到 24)
        x[Mech03IoMap.X6_LiftTop_d0] = false;
        snap = controller.Step(x, new PanelInputs(MainMode.Homing, WorkSubMode.SingleCycle, true, false), t = t.AddMilliseconds(50));
        Assert.Equal(MachineState.Step23_HomingLiftUp, snap.State);
    }

    [Fact]
    public void PanelInputsFromPlc_ShouldDecodeSwitchesAndNcEmsCorrectly()
    {
        bool[] x = new bool[16];
        x[Mech03IoMap.X13_Cos1_Mode] = true;
        x[Mech03IoMap.X15_Cos2_Continuous] = true;
        x[Mech03IoMap.X16_StartReset] = true;
        x[Mech03IoMap.X17_Ems_NC] = false;

        PanelInputs panel = PanelInputs.FromPlcInputs(x);
        Assert.Equal(MainMode.Work, panel.MainMode);
        Assert.Equal(WorkSubMode.ContinuousCycle, panel.WorkSubMode);
        Assert.True(panel.StartResetPressed);
        Assert.True(panel.EmsTriggered);
    }
}
