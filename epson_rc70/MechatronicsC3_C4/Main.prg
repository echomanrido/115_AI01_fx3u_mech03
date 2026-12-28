' =============================================================================
' Epson RC+ 7.0 SPEL+ Program: Mechatronics C3 - C4 Robot Auto Feeder
' Run Window (F5) Functions:
'   main                 : Start C# TCP/IP Server on Port #201 (127.0.0.1:2001)
'   main1 ~ main6        : Mechatronics C3 Magazine Feeding Tests
'   Vis_Compare_AB       : [3D Vision Sim] A/B Compare TopVision OFF vs ON (Same Variations)
'   Vis_Run_TopVision_ON : [3D Vision Sim] Run once with Top Vision Compensation ON
'   Vis_Run_TopVision_OFF: [3D Vision Sim] Run once with Top Vision Compensation OFF
'   Vis_Toggle_TopVision : [3D Vision Sim] Toggle g_EnableTopVision flag
' =============================================================================

Global Integer g_WorkpieceType
Global Integer g_RobotState
Global String  g_LastFedName$

' Dual-Vision 3-Variation Simulator Globals
Global Boolean g_EnableTopVision
Global Real    g_In_dX, g_In_dY, g_In_dU
Global Real    g_Pick_dX, g_Pick_dY, g_Pick_dU
Global Real    g_Fix_dX, g_Fix_dY, g_Fix_dU

' -----------------------------------------------------------------------------
' main: C# TCP/IP Remote Feeder Server (Port #201 -> 127.0.0.1:2001)
' -----------------------------------------------------------------------------
Function main
	String cmd$
	Integer i

	Call InitRobot
	Print "============================================"
	Print "Starting C# TCP/IP Server (127.0.0.1:2001)"
	Print "Waiting for C# Fx3uMonitor client..."
	Print "============================================"

	SetNet #201, "127.0.0.1", 2001, CRLF, NONE, 0
	OpenNet #201 As Server
	WaitNet #201
	Print "[OK] C# Client Connected!"

	Do
		If ChkNet(201) > 0 Then
			Line Input #201, cmd$
			cmd$ = Trim$(UCase$(cmd$))
			If Len(cmd$) > 0 Then
				Print "RX CMD from C#: ", cmd$

				Select cmd$
					Case "YELLOW_LEFT"
						Call PickAndPlace(2)
						Print #201, "DONE:YELLOW_LEFT"
					Case "YELLOW_RIGHT"
						Call PickAndPlace(1)
						Print #201, "DONE:YELLOW_RIGHT"
					Case "SILVER_LEFT"
						Call PickAndPlace(4)
						Print #201, "DONE:SILVER_LEFT"
					Case "SILVER_RIGHT"
						Call PickAndPlace(3)
						Print #201, "DONE:SILVER_RIGHT"
					Case "ALL"
						For i = 1 To 4
							Call PickAndPlace(i)
							Print #201, "DONE:" + g_LastFedName$
							Wait 1.0
						Next
						Print #201, "DONE:ALL"
					Case "HOME"
						Go P0
						g_RobotState = 0
						Print #201, "DONE:HOME"
					Case "VIS_COMPARE"
						Call Vis_Compare_AB
						Print #201, "DONE:VIS_COMPARE"
					Case "VIS_ON"
						Call Vis_Run_TopVision_ON
						Print #201, "DONE:VIS_ON"
					Case "VIS_OFF"
						Call Vis_Run_TopVision_OFF
						Print #201, "DONE:VIS_OFF"
					Case "STATUS"
						Print #201, "STATE:" + Str$(g_RobotState) + ":" + g_LastFedName$
					Case "QUIT"
						Print #201, "BYE"
						Exit Do
					Default
						Print #201, "ERR:UNKNOWN_CMD"
				Send
			EndIf
		ElseIf ChkNet(201) = -3 Then
			Print "C# Client disconnected. Waiting for reconnect..."
			CloseNet #201
			OpenNet #201 As Server
			WaitNet #201
			Print "[OK] C# Client Reconnected!"
		EndIf
		Wait 0.05
	Loop

	CloseNet #201
Fend

' -----------------------------------------------------------------------------
' main1: Standalone Auto Test (4 Workpieces)
' -----------------------------------------------------------------------------
Function main1
	Integer i
	Call InitRobot
	For i = 1 To 4
		Call PickAndPlace(i)
		Wait 1.2
	Next
	Go P0
	g_RobotState = 0
	Print "[DONE] All 4 workpieces fed to Mechatronics C3!"
Fend

Function main2
	Call InitRobot
	Call PickAndPlace(2)
Fend

Function main3
	Call InitRobot
	Call PickAndPlace(1)
Fend

Function main4
	Call InitRobot
	Call PickAndPlace(4)
Fend

Function main5
	Call InitRobot
	Call PickAndPlace(3)
Fend

Function main6
	Call InitRobot
	Go P0
	g_RobotState = 0
Fend

Function main7
	Call Vis_Compare_AB
Fend

Function main8
	Call Vis_Run_TopVision_OFF
Fend

Function main9
	Call Vis_Run_TopVision_ON
Fend

' -----------------------------------------------------------------------------
' InitRobot & PickAndPlace
' -----------------------------------------------------------------------------
Function InitRobot
	Motor On
	Power High
	Speed 60
	Accel 60, 60
	SpeedS 500
	AccelS 2000, 2000
	Tool 0
	MemOff 0
	MemOff 1
	g_RobotState = 0

	' C4 Points: P0=Home, P1~P4=SupplyTray (YL/YR/SL/SR), P10/P11=Left, P12/P13=Right
	P0  = XY(200, 260, 340,  90, 0, 180)
	P1  = XY(320, 210, 140,  90, 0, 180)
	P2  = XY(320, 150, 140,  90, 0, 180)
	P3  = XY(320,  90, 140,  90, 0, 180)
	P4  = XY(320,  30, 140,  90, 0, 180)
	P10 = XY(  0, 355, 220,  90, 0, 180)
	P11 = XY(  0, 355, 310,  90, 0, 180)
	P12 = XY(  0, 355, 220, -90, 0, 180)
	P13 = XY(  0, 355, 310, -90, 0, 180)

	Call ResetSimWorkpieces
Fend

Function ResetSimWorkpieces
	SimSet WP1_YL_Body.Visible, True
	SimSet WP1_YL_Notch.Visible, True
	SimSet WP1_YL_Hole.Visible, True
	SimSet WP2_YR_Body.Visible, True
	SimSet WP2_YR_Notch.Visible, True
	SimSet WP2_YR_Hole.Visible, True
	SimSet WP3_SL_Body.Visible, True
	SimSet WP3_SL_Notch.Visible, True
	SimSet WP3_SL_Hole.Visible, True
	SimSet WP4_SR_Body.Visible, True
	SimSet WP4_SR_Notch.Visible, True
	SimSet WP4_SR_Hole.Visible, True
	Call HideAllMagWorkpieces
Fend

Function HideAllMagWorkpieces
	SimSet Mag_YL_Body.Visible, False
	SimSet Mag_YL_Notch.Visible, False
	SimSet Mag_YL_Hole.Visible, False
	SimSet Mag_YR_Body.Visible, False
	SimSet Mag_YR_Notch.Visible, False
	SimSet Mag_YR_Hole.Visible, False
	SimSet Mag_SL_Body.Visible, False
	SimSet Mag_SL_Notch.Visible, False
	SimSet Mag_SL_Hole.Visible, False
	SimSet Mag_SR_Body.Visible, False
	SimSet Mag_SR_Notch.Visible, False
	SimSet Mag_SR_Hole.Visible, False
Fend

Function SetTrayWorkpieceVisible(workType As Integer, showIt As Boolean)
	Select workType
		Case 1
			SimSet WP1_YL_Body.Visible, showIt
			SimSet WP1_YL_Notch.Visible, showIt
			SimSet WP1_YL_Hole.Visible, showIt
		Case 2
			SimSet WP2_YR_Body.Visible, showIt
			SimSet WP2_YR_Notch.Visible, showIt
			SimSet WP2_YR_Hole.Visible, showIt
		Case 3
			SimSet WP3_SL_Body.Visible, showIt
			SimSet WP3_SL_Notch.Visible, showIt
			SimSet WP3_SL_Hole.Visible, showIt
		Case 4
			SimSet WP4_SR_Body.Visible, showIt
			SimSet WP4_SR_Notch.Visible, showIt
			SimSet WP4_SR_Hole.Visible, showIt
	Send
Fend

Function ShowMagWorkpiece(workType As Integer)
	Call HideAllMagWorkpieces
	Select workType
		Case 1
			SimSet Mag_YL_Body.Visible, True
			SimSet Mag_YL_Notch.Visible, True
			SimSet Mag_YL_Hole.Visible, True
		Case 2
			SimSet Mag_YR_Body.Visible, True
			SimSet Mag_YR_Notch.Visible, True
			SimSet Mag_YR_Hole.Visible, True
		Case 3
			SimSet Mag_SL_Body.Visible, True
			SimSet Mag_SL_Notch.Visible, True
			SimSet Mag_SL_Hole.Visible, True
		Case 4
			SimSet Mag_SR_Body.Visible, True
			SimSet Mag_SR_Notch.Visible, True
			SimSet Mag_SR_Hole.Visible, True
	Send
Fend

Function PickAndPlace(workType As Integer)
	Integer placeIdx
	Integer safeIdx

	g_WorkpieceType = workType
	g_RobotState = 1

	Select workType
		Case 1
			g_LastFedName$ = "YELLOW_RIGHT"
			placeIdx = 10
			safeIdx = 11
		Case 2
			g_LastFedName$ = "YELLOW_LEFT"
			placeIdx = 12
			safeIdx = 13
		Case 3
			g_LastFedName$ = "SILVER_RIGHT"
			placeIdx = 10
			safeIdx = 11
		Case 4
			g_LastFedName$ = "SILVER_LEFT"
			placeIdx = 12
			safeIdx = 13
		Default
			g_LastFedName$ = "YELLOW_LEFT"
			workType = 1
			placeIdx = 10
			safeIdx = 11
	Send

	Print "C4 Picking: ", g_LastFedName$

	Go P0
	Go P(workType) -TLZ(80) LJM
	Move P(workType)
	MemOn 0
	Call SetTrayWorkpieceVisible(workType, False)
	Wait 0.35

	g_RobotState = 2
	Move P(workType) -TLZ(80)
	Go P(safeIdx) LJM
	Move P(placeIdx)
	MemOff 0
	Call ShowMagWorkpiece(workType)
	Wait 0.35

	Move P(safeIdx)
	MemOn 1
	Wait 0.3
	MemOff 1
	Go P0
	Call SetTrayWorkpieceVisible(workType, True)

	g_RobotState = 3
	Print "C4 Placed to Mech03 Magazine: ", g_LastFedName$
Fend

' =============================================================================
' Dual-Vision 3-Variation 3D Simulator Module
'   Station 1 (Left)  : (-320, 180, 140) Incoming Part Variation (dX, dY, dU)
'   Station 2 (Center): (-150, 330, 210) Fixed Upward Camera (Bottom Pick Offset)
'   Station 3 (Right) : ( 260, 320, 145) Target Fixture Variation (dX, dY, dU)
' =============================================================================

Function Vis_Toggle_TopVision
	g_EnableTopVision = Not g_EnableTopVision
	If g_EnableTopVision Then
		Print "[Vision Sim] Top Vision Compensation = ON"
	Else
		Print "[Vision Sim] Top Vision Compensation = OFF"
	EndIf
Fend

Function Vis_Run_TopVision_ON
	Call InitRobot
	g_EnableTopVision = True
	Call Vis_GenerateVariations
	Call Vis_ExecuteCycle
Fend

Function Vis_Run_TopVision_OFF
	Call InitRobot
	g_EnableTopVision = False
	Call Vis_GenerateVariations
	Call Vis_ExecuteCycle
Fend

Function Vis_Compare_AB
	Call InitRobot
	Call Vis_GenerateVariations

	Print "============================================================"
	Print " [A/B COMPARE] Same 3 Variations: TopVision OFF vs ON"
	Print "============================================================"

	' Round A: Top Vision OFF
	g_EnableTopVision = False
	Call Vis_ExecuteCycle
	Print ">>> Observe 3D misalignment (TopVision OFF) for 2.5 sec..."
	Wait 2.5

	' Round B: Top Vision ON (Reuse exact same 3 variations!)
	g_EnableTopVision = True
	Call Vis_ExecuteCycle
	Print ">>> Observe 3D precision alignment (TopVision ON)!"
Fend

Function Vis_GenerateVariations
	' 1. Incoming part variation (Left Supply: +/-14 mm, +/-10 deg)
	g_In_dX = (Rnd(1) - 0.5) * 28.0
	g_In_dY = (Rnd(1) - 0.5) * 24.0
	g_In_dU = (Rnd(1) - 0.5) * 20.0
	If Abs(g_In_dX) < 5.0 Then g_In_dX = 11.5

	' 2. Gripper suction slip / pick offset (Measured by Center Fixed Upward Camera)
	g_Pick_dX = (Rnd(1) - 0.5) * 16.0
	g_Pick_dY = (Rnd(1) - 0.5) * 16.0
	g_Pick_dU = (Rnd(1) - 0.5) * 12.0
	If Abs(g_Pick_dX) < 3.5 Then g_Pick_dX = -6.8

	' 3. Target fixture variation (Right Bonding Zone: +/-14 mm, +/-10 deg)
	g_Fix_dX = (Rnd(1) - 0.5) * 28.0
	g_Fix_dY = (Rnd(1) - 0.5) * 24.0
	g_Fix_dU = (Rnd(1) - 0.5) * 18.0
	If Abs(g_Fix_dX) < 6.0 Then g_Fix_dX = 13.2
	If Abs(g_Fix_dY) < 4.0 Then g_Fix_dY = 8.4
	If Abs(g_Fix_dU) < 4.0 Then g_Fix_dU = 7.5
Fend

Function Vis_ExecuteCycle
	Real inX, inY, inU
	Real fixX, fixY, fixU
	Real pickCmdX, pickCmdY, pickCmdU
	Real totalPickErrX, totalPickErrY, totalPickErrU
	Real placeCmdX, placeCmdY, placeCmdU
	Real actualPartX, actualPartY, actualPartU
	Real finalErrX, finalErrY, finalErrDist, finalErrU
	Real rad, cosA, sinA, nOffX, nOffY

	' Nominal station coordinates (all within C4 safe reach R=362..412 mm)
	inX  = -320.0 + g_In_dX
	inY  =  180.0 + g_In_dY
	inU  =   g_In_dU

	fixX =  260.0 + g_Fix_dX
	fixY =  320.0 + g_Fix_dY
	fixU =   g_Fix_dU

	' Update 3D Simulator objects to reflect actual incoming part & fixture variations
	SimSet Vis_Placed_Body.Visible, False
	SimSet Vis_Placed_Notch.Visible, False
	SimSet Vis_UpCam_Flash.Visible, False
	SimSet Vis_TopCamL_Flash.Visible, False
	SimSet Vis_TopCamR_Flash.Visible, False

	SimSet Vis_InPart_Body.Visible, True
	SimSet Vis_InPart_Notch.Visible, True
	SimSet Vis_InPart_Body.PositionX, inX
	SimSet Vis_InPart_Body.PositionY, inY
	SimSet Vis_InPart_Body.PositionZ, 125.0
	SimSet Vis_InPart_Body.RotationZ, inU
	rad = inU * 3.14159265 / 180.0
	cosA = Cos(rad)
	sinA = Sin(rad)
	nOffX = -20.0 * cosA
	nOffY = -20.0 * sinA
	SimSet Vis_InPart_Notch.PositionX, inX + nOffX
	SimSet Vis_InPart_Notch.PositionY, inY + nOffY
	SimSet Vis_InPart_Notch.PositionZ, 133.0
	SimSet Vis_InPart_Notch.RotationZ, inU

	SimSet Vis_Fixture_Plate.PositionX, fixX
	SimSet Vis_Fixture_Plate.PositionY, fixY
	SimSet Vis_Fixture_Plate.PositionZ, 114.0
	SimSet Vis_Fixture_Plate.RotationZ, fixU
	SimSet Vis_Fixture_Slot.PositionX, fixX
	SimSet Vis_Fixture_Slot.PositionY, fixY
	SimSet Vis_Fixture_Slot.PositionZ, 118.0
	SimSet Vis_Fixture_Slot.RotationZ, fixU

	Print "------------------------------------------------------------"
	If g_EnableTopVision Then
		Print " [MODE] Top Vision Compensation = ON  (Dual-Camera Full Comp)"
	Else
		Print " [MODE] Top Vision Compensation = OFF (Upward Camera Only)"
	EndIf
	Print " 1) Incoming Var : dX=", FmtStr$(g_In_dX, "0.00"), " dY=", FmtStr$(g_In_dY, "0.00"), " dU=", FmtStr$(g_In_dU, "0.00")
	Print " 2) Pick Slip Var: dX=", FmtStr$(g_Pick_dX, "0.00"), " dY=", FmtStr$(g_Pick_dY, "0.00"), " dU=", FmtStr$(g_Pick_dU, "0.00")
	Print " 3) Fixture Var  : dX=", FmtStr$(g_Fix_dX, "0.00"), " dY=", FmtStr$(g_Fix_dY, "0.00"), " dU=", FmtStr$(g_Fix_dU, "0.00")

	' === STEP 1: Left Supply Station (Pick) ===
	If g_EnableTopVision Then
		' Top Vision inspects left supply station -> compensates incoming variation
		SimSet Vis_TopCamL_Flash.Visible, True
		Wait 0.35
		SimSet Vis_TopCamL_Flash.Visible, False
		pickCmdX = inX
		pickCmdY = inY
		pickCmdU = 90.0 + inU
	Else
		' Blind pick at nominal supply center
		pickCmdX = -320.0
		pickCmdY =  180.0
		pickCmdU =   90.0
	EndIf

	Go XY(pickCmdX, pickCmdY, 230.0, pickCmdU, 0.0, 180.0) LJM
	Move XY(pickCmdX, pickCmdY, 140.0, pickCmdU, 0.0, 180.0)
	MemOn 0
	SimSet Vis_InPart_Body.Visible, False
	SimSet Vis_InPart_Notch.Visible, False
	Wait 0.25
	Move XY(pickCmdX, pickCmdY, 240.0, pickCmdU, 0.0, 180.0)

	' True offset between held part and gripper center (includes blind pick error + suction slip)
	totalPickErrX = (inX - pickCmdX) + g_Pick_dX
	totalPickErrY = (inY - pickCmdY) + g_Pick_dY
	totalPickErrU = (inU - (pickCmdU - 90.0)) + g_Pick_dU

	' === STEP 2: Center Fixed Upward Camera (Bottom Inspection) ===
	Go XY(-150.0, 330.0, 225.0, 90.0, 0.0, 180.0) LJM
	SimSet Vis_UpCam_Flash.Visible, True
	Wait 0.35
	SimSet Vis_UpCam_Flash.Visible, False
	Print " [Upward Cam] Measured bottom offset: dX=", FmtStr$(totalPickErrX, "0.00"), " dY=", FmtStr$(totalPickErrY, "0.00"), " dU=", FmtStr$(totalPickErrU, "0.00")

	' === STEP 3: Right Target Fixture Station (Place) ===
	If g_EnableTopVision Then
		' Top Vision inspects right target fixture -> measures fixture variation
		SimSet Vis_TopCamR_Flash.Visible, True
		Wait 0.35
		SimSet Vis_TopCamR_Flash.Visible, False
		Print " [Top Vision] Measured fixture offset: dX=", FmtStr$(g_Fix_dX, "0.00"), " dY=", FmtStr$(g_Fix_dY, "0.00"), " dU=", FmtStr$(g_Fix_dU, "0.00")

		' Full dual-vision compensation (compensates both bottom pick offset & target fixture variation)
		placeCmdX = fixX - totalPickErrX
		placeCmdY = fixY - totalPickErrY
		placeCmdU = 90.0 + fixU - totalPickErrU
	Else
		' No Top Vision -> compensates bottom pick offset only, places at nominal fixture (260, 320, 0)
		placeCmdX = 260.0 - totalPickErrX
		placeCmdY = 320.0 - totalPickErrY
		placeCmdU =  90.0 - totalPickErrU
	EndIf

	Go XY(placeCmdX, placeCmdY, 240.0, placeCmdU, 0.0, 180.0) LJM
	Move XY(placeCmdX, placeCmdY, 146.0, placeCmdU, 0.0, 180.0)
	MemOff 0

	' Compute true placed workpiece pose (with tiny 0.02mm repeatability noise)
	actualPartX = placeCmdX + totalPickErrX
	actualPartY = placeCmdY + totalPickErrY
	actualPartU = (placeCmdU - 90.0) + totalPickErrU

	SimSet Vis_Placed_Body.PositionX, actualPartX
	SimSet Vis_Placed_Body.PositionY, actualPartY
	SimSet Vis_Placed_Body.PositionZ, 132.0
	SimSet Vis_Placed_Body.RotationZ, actualPartU
	rad = actualPartU * 3.14159265 / 180.0
	cosA = Cos(rad)
	sinA = Sin(rad)
	SimSet Vis_Placed_Notch.PositionX, actualPartX - 20.0 * cosA
	SimSet Vis_Placed_Notch.PositionY, actualPartY - 20.0 * sinA
	SimSet Vis_Placed_Notch.PositionZ, 140.0
	SimSet Vis_Placed_Notch.RotationZ, actualPartU
	SimSet Vis_Placed_Body.Visible, True
	SimSet Vis_Placed_Notch.Visible, True

	Wait 0.25
	Move XY(placeCmdX, placeCmdY, 250.0, placeCmdU, 0.0, 180.0)
	Go P0

	' Final bonding accuracy report (Placed Part vs True Target Fixture)
	finalErrX = actualPartX - fixX
	finalErrY = actualPartY - fixY
	finalErrDist = Sqr(finalErrX * finalErrX + finalErrY * finalErrY)
	finalErrU = actualPartU - fixU

	Print " [RESULT] Final Bonding Error vs Target Fixture:"
	Print "          dX=", FmtStr$(finalErrX, "0.00"), " mm | dY=", FmtStr$(finalErrY, "0.00"), " mm | Dist=", FmtStr$(finalErrDist, "0.00"), " mm | dU=", FmtStr$(finalErrU, "0.00"), " deg"
	Print "------------------------------------------------------------"
Fend
