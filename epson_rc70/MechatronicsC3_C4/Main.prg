' =============================================================================
' Epson RC+ 7.0 SPEL+ Program: Mechatronics C3 - C4 Robot Auto Feeder
' Integrated Realistic Dual-Vision 3-Variation 3D Simulator + C# TCP/IP Server
' Run Window (F5) Functions:
'   main                 : Start C# TCP/IP Server on Port #201 (127.0.0.1:2001)
'   main1 ~ main6        : Mechatronics C3 Magazine Feeding Tests (with Vision)
'   main7                : [A/B Compare] Same 3 Variations -> Mech03 Magazine
'   main8                : [3-Station Sim] TopVision OFF -> Right Fixture
'   main9                : [3-Station Sim] TopVision ON  -> Right Fixture
' =============================================================================

Global Integer g_WorkpieceType
Global Integer g_RobotState
Global String  g_LastFedName$
Global Boolean g_NetConnected

' Dual-Vision 3-Variation Simulator Globals
Global Boolean g_EnableTopVision
Global Boolean g_ReuseVariations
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
	g_NetConnected = False
	Print "============================================"
	Print "Starting C# TCP/IP Server (127.0.0.1:2001)"
	Print "Waiting for C# Fx3uMonitor client..."
	Print "============================================"

	SetNet #201, "127.0.0.1", 2001, CRLF, NONE, 0
	OpenNet #201 As Server
	WaitNet #201
	g_NetConnected = True
	Print "[OK] C# Client Connected!"
	Call SendVisionStateToNet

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
						Call PickAndPlace_Compare_AB(2)
						Print #201, "DONE:VIS_COMPARE"
					Case "VIS_COMPARE_STATION"
						Call Vis_Compare_AB
						Print #201, "DONE:VIS_COMPARE_STATION"
					Case "VIS_ON"
						g_EnableTopVision = True
						Print "[Vision] Top Vision Compensation switched ON"
						Call SendVisionStateToNet
						Print #201, "DONE:VIS_ON"
					Case "VIS_OFF"
						g_EnableTopVision = False
						Print "[Vision] Top Vision Compensation switched OFF"
						Call SendVisionStateToNet
						Print #201, "DONE:VIS_OFF"
					Case "STATUS"
						Call SendVisionStateToNet
						Print #201, "STATE:" + Str$(g_RobotState) + ":" + g_LastFedName$
					Case "QUIT"
						Print #201, "BYE"
						Exit Do
					Default
						Print #201, "ERR:UNKNOWN_CMD"
				Send
			EndIf
		ElseIf ChkNet(201) = -3 Then
			g_NetConnected = False
			Print "C# Client disconnected. Waiting for reconnect..."
			CloseNet #201
			OpenNet #201 As Server
			WaitNet #201
			g_NetConnected = True
			Print "[OK] C# Client Reconnected!"
			Call SendVisionStateToNet
		EndIf
		Wait 0.05
	Loop

	g_NetConnected = False
	CloseNet #201
Fend

Function SendVisionStateToNet
	If g_NetConnected Then
		If g_EnableTopVision Then
			Print #201, "VIS_STATE:ON"
		Else
			Print #201, "VIS_STATE:OFF"
		EndIf
	EndIf
Fend

Function SendVisionResultToNet(modeTag$ As String, workName$ As String, errX As Real, errY As Real, errDist As Real, errU As Real, judge$ As String)
	String msg$
	If g_NetConnected Then
		msg$ = "VIS_RESULT:" + modeTag$ + "|" + workName$ + "|"
		msg$ = msg$ + FmtStr$(g_In_dX, "0.00") + "," + FmtStr$(g_In_dY, "0.00") + "," + FmtStr$(g_In_dU, "0.00") + "|"
		msg$ = msg$ + FmtStr$(g_Pick_dX, "0.00") + "," + FmtStr$(g_Pick_dY, "0.00") + "," + FmtStr$(g_Pick_dU, "0.00") + "|"
		msg$ = msg$ + FmtStr$(g_Fix_dX, "0.00") + "," + FmtStr$(g_Fix_dY, "0.00") + "," + FmtStr$(g_Fix_dU, "0.00") + "|"
		msg$ = msg$ + FmtStr$(errX, "0.00") + "," + FmtStr$(errY, "0.00") + "," + FmtStr$(errDist, "0.00") + "," + FmtStr$(errU, "0.00") + "|"
		msg$ = msg$ + judge$
		Print #201, msg$
	EndIf
Fend

' -----------------------------------------------------------------------------
' main1 ~ main9: Standalone Run Window (F5) Tests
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
	Call InitRobot
	Call PickAndPlace_Compare_AB(2)
Fend

Function main8
	Call Vis_Run_TopVision_OFF
Fend

Function main9
	Call Vis_Run_TopVision_ON
Fend

' -----------------------------------------------------------------------------
' InitRobot & 3D Workpiece Pose Helpers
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
	g_EnableTopVision = True
	g_ReuseVariations = False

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
	Call SetTrayWorkpiecePose(1, 320.0, 210.0, 125.0, 0.0)
	Call SetTrayWorkpiecePose(2, 320.0, 150.0, 125.0, 0.0)
	Call SetTrayWorkpiecePose(3, 320.0,  90.0, 125.0, 0.0)
	Call SetTrayWorkpiecePose(4, 320.0,  30.0, 125.0, 0.0)
	Call SetTrayWorkpieceVisible(1, True)
	Call SetTrayWorkpieceVisible(2, True)
	Call SetTrayWorkpieceVisible(3, True)
	Call SetTrayWorkpieceVisible(4, True)
	Call HideAllMagWorkpieces
	SimSet Vis_UpCam_Flash.Visible, False
	SimSet Vis_TopCamL_Flash.Visible, False
	SimSet Vis_TopCamR_Flash.Visible, False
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

Function SetTrayWorkpiecePose(workType As Integer, posX As Real, posY As Real, posZ As Real, rotDeg As Real)
	Real rad, cosA, sinA
	Real nOff, hOff
	rad = rotDeg * 3.14159265 / 180.0
	cosA = Cos(rad)
	sinA = Sin(rad)

	Select workType
		Case 1
			nOff = -24.0
			hOff =  26.0
			SimSet WP1_YL_Body.PositionX, posX
			SimSet WP1_YL_Body.PositionY, posY
			SimSet WP1_YL_Body.PositionZ, posZ
			SimSet WP1_YL_Body.RotationZ, rotDeg
			SimSet WP1_YL_Notch.PositionX, posX + nOff * cosA
			SimSet WP1_YL_Notch.PositionY, posY + nOff * sinA
			SimSet WP1_YL_Notch.PositionZ, posZ + 9.0
			SimSet WP1_YL_Notch.RotationZ, rotDeg
			SimSet WP1_YL_Hole.PositionX, posX + hOff * cosA
			SimSet WP1_YL_Hole.PositionY, posY + hOff * sinA
			SimSet WP1_YL_Hole.PositionZ, posZ + 15.5
			SimSet WP1_YL_Hole.RotationZ, rotDeg
		Case 2
			nOff =  24.0
			hOff = -26.0
			SimSet WP2_YR_Body.PositionX, posX
			SimSet WP2_YR_Body.PositionY, posY
			SimSet WP2_YR_Body.PositionZ, posZ
			SimSet WP2_YR_Body.RotationZ, rotDeg
			SimSet WP2_YR_Notch.PositionX, posX + nOff * cosA
			SimSet WP2_YR_Notch.PositionY, posY + nOff * sinA
			SimSet WP2_YR_Notch.PositionZ, posZ + 9.0
			SimSet WP2_YR_Notch.RotationZ, rotDeg
			SimSet WP2_YR_Hole.PositionX, posX + hOff * cosA
			SimSet WP2_YR_Hole.PositionY, posY + hOff * sinA
			SimSet WP2_YR_Hole.PositionZ, posZ + 15.5
			SimSet WP2_YR_Hole.RotationZ, rotDeg
		Case 3
			nOff = -24.0
			hOff =  26.0
			SimSet WP3_SL_Body.PositionX, posX
			SimSet WP3_SL_Body.PositionY, posY
			SimSet WP3_SL_Body.PositionZ, posZ
			SimSet WP3_SL_Body.RotationZ, rotDeg
			SimSet WP3_SL_Notch.PositionX, posX + nOff * cosA
			SimSet WP3_SL_Notch.PositionY, posY + nOff * sinA
			SimSet WP3_SL_Notch.PositionZ, posZ + 9.0
			SimSet WP3_SL_Notch.RotationZ, rotDeg
			SimSet WP3_SL_Hole.PositionX, posX + hOff * cosA
			SimSet WP3_SL_Hole.PositionY, posY + hOff * sinA
			SimSet WP3_SL_Hole.PositionZ, posZ + 15.5
			SimSet WP3_SL_Hole.RotationZ, rotDeg
		Case 4
			nOff =  24.0
			hOff = -26.0
			SimSet WP4_SR_Body.PositionX, posX
			SimSet WP4_SR_Body.PositionY, posY
			SimSet WP4_SR_Body.PositionZ, posZ
			SimSet WP4_SR_Body.RotationZ, rotDeg
			SimSet WP4_SR_Notch.PositionX, posX + nOff * cosA
			SimSet WP4_SR_Notch.PositionY, posY + nOff * sinA
			SimSet WP4_SR_Notch.PositionZ, posZ + 9.0
			SimSet WP4_SR_Notch.RotationZ, rotDeg
			SimSet WP4_SR_Hole.PositionX, posX + hOff * cosA
			SimSet WP4_SR_Hole.PositionY, posY + hOff * sinA
			SimSet WP4_SR_Hole.PositionZ, posZ + 15.5
			SimSet WP4_SR_Hole.RotationZ, rotDeg
	Send
Fend

Function ShowMagWorkpieceAt(workType As Integer, posX As Real, posY As Real, rotDeg As Real)
	Real rad, cosA, sinA
	Real nOff, hOff
	rad = rotDeg * 3.14159265 / 180.0
	cosA = Cos(rad)
	sinA = Sin(rad)

	Call HideAllMagWorkpieces
	Select workType
		Case 1
			nOff = -24.0
			hOff =  26.0
			SimSet Mag_YL_Body.PositionX, posX
			SimSet Mag_YL_Body.PositionY, posY
			SimSet Mag_YL_Body.PositionZ, 87.0
			SimSet Mag_YL_Body.RotationZ, rotDeg
			SimSet Mag_YL_Notch.PositionX, posX + nOff * cosA
			SimSet Mag_YL_Notch.PositionY, posY + nOff * sinA
			SimSet Mag_YL_Notch.PositionZ, 96.0
			SimSet Mag_YL_Notch.RotationZ, rotDeg
			SimSet Mag_YL_Hole.PositionX, posX + hOff * cosA
			SimSet Mag_YL_Hole.PositionY, posY + hOff * sinA
			SimSet Mag_YL_Hole.PositionZ, 102.5
			SimSet Mag_YL_Hole.RotationZ, rotDeg
			SimSet Mag_YL_Body.Visible, True
			SimSet Mag_YL_Notch.Visible, True
			SimSet Mag_YL_Hole.Visible, True
		Case 2
			nOff =  24.0
			hOff = -26.0
			SimSet Mag_YR_Body.PositionX, posX
			SimSet Mag_YR_Body.PositionY, posY
			SimSet Mag_YR_Body.PositionZ, 87.0
			SimSet Mag_YR_Body.RotationZ, rotDeg
			SimSet Mag_YR_Notch.PositionX, posX + nOff * cosA
			SimSet Mag_YR_Notch.PositionY, posY + nOff * sinA
			SimSet Mag_YR_Notch.PositionZ, 96.0
			SimSet Mag_YR_Notch.RotationZ, rotDeg
			SimSet Mag_YR_Hole.PositionX, posX + hOff * cosA
			SimSet Mag_YR_Hole.PositionY, posY + hOff * sinA
			SimSet Mag_YR_Hole.PositionZ, 102.5
			SimSet Mag_YR_Hole.RotationZ, rotDeg
			SimSet Mag_YR_Body.Visible, True
			SimSet Mag_YR_Notch.Visible, True
			SimSet Mag_YR_Hole.Visible, True
		Case 3
			nOff = -24.0
			hOff =  26.0
			SimSet Mag_SL_Body.PositionX, posX
			SimSet Mag_SL_Body.PositionY, posY
			SimSet Mag_SL_Body.PositionZ, 87.0
			SimSet Mag_SL_Body.RotationZ, rotDeg
			SimSet Mag_SL_Notch.PositionX, posX + nOff * cosA
			SimSet Mag_SL_Notch.PositionY, posY + nOff * sinA
			SimSet Mag_SL_Notch.PositionZ, 96.0
			SimSet Mag_SL_Notch.RotationZ, rotDeg
			SimSet Mag_SL_Hole.PositionX, posX + hOff * cosA
			SimSet Mag_SL_Hole.PositionY, posY + hOff * sinA
			SimSet Mag_SL_Hole.PositionZ, 102.5
			SimSet Mag_SL_Hole.RotationZ, rotDeg
			SimSet Mag_SL_Body.Visible, True
			SimSet Mag_SL_Notch.Visible, True
			SimSet Mag_SL_Hole.Visible, True
		Case 4
			nOff =  24.0
			hOff = -26.0
			SimSet Mag_SR_Body.PositionX, posX
			SimSet Mag_SR_Body.PositionY, posY
			SimSet Mag_SR_Body.PositionZ, 87.0
			SimSet Mag_SR_Body.RotationZ, rotDeg
			SimSet Mag_SR_Notch.PositionX, posX + nOff * cosA
			SimSet Mag_SR_Notch.PositionY, posY + nOff * sinA
			SimSet Mag_SR_Notch.PositionZ, 96.0
			SimSet Mag_SR_Notch.RotationZ, rotDeg
			SimSet Mag_SR_Hole.PositionX, posX + hOff * cosA
			SimSet Mag_SR_Hole.PositionY, posY + hOff * sinA
			SimSet Mag_SR_Hole.PositionZ, 102.5
			SimSet Mag_SR_Hole.RotationZ, rotDeg
			SimSet Mag_SR_Body.Visible, True
			SimSet Mag_SR_Notch.Visible, True
			SimSet Mag_SR_Hole.Visible, True
	Send
Fend

Function FlashTopCamAt(flashX As Real, flashY As Real, flashZ As Real)
	SimSet Vis_TopCamR_Flash.PositionX, flashX
	SimSet Vis_TopCamR_Flash.PositionY, flashY
	SimSet Vis_TopCamR_Flash.PositionZ, flashZ
	SimSet Vis_TopCamR_Flash.Visible, True
	Wait 0.22
	SimSet Vis_TopCamR_Flash.Visible, False
	Wait 0.08
	SimSet Vis_TopCamR_Flash.Visible, True
	Wait 0.22
	SimSet Vis_TopCamR_Flash.Visible, False
	' Restore to right bonding station default
	SimSet Vis_TopCamR_Flash.PositionX, 260.0
	SimSet Vis_TopCamR_Flash.PositionY, 320.0
	SimSet Vis_TopCamR_Flash.PositionZ, 250.0
Fend

' -----------------------------------------------------------------------------
' PickAndPlace_Compare_AB: Same 3 Variations A/B Compare directly into Magazine
' -----------------------------------------------------------------------------
Function PickAndPlace_Compare_AB(workType As Integer)
	Boolean savedFlag
	savedFlag = g_EnableTopVision

	' Generate one shared variation set for fair A/B comparison
	Call Vis_GenerateVariations
	g_In_dX  = g_In_dX  * 0.55
	g_In_dY  = g_In_dY  * 0.55
	g_In_dU  = g_In_dU  * 0.65
	g_Fix_dX = g_Fix_dX * 0.55
	g_Fix_dY = g_Fix_dY * 0.55
	g_Fix_dU = g_Fix_dU * 0.65

	Print "============================================================"
	Print " [A/B COMPARE -> MECH03 MAGAZINE] Same 3 Variations"
	Print "============================================================"

	' Round A: Top Vision OFF
	g_EnableTopVision = False
	Call SendVisionStateToNet
	g_ReuseVariations = True
	Call PickAndPlace(workType)
	Print ">>> [Round A: TopVision OFF] Observe misaligned part in magazine (2.5s)..."
	Wait 2.5

	' Round B: Top Vision ON (Exact same 3 variations)
	g_EnableTopVision = True
	Call SendVisionStateToNet
	g_ReuseVariations = True
	Call PickAndPlace(workType)
	Print ">>> [Round B: TopVision ON] Observe precision alignment in magazine!"

	g_ReuseVariations = False
	g_EnableTopVision = savedFlag
	Call SendVisionStateToNet
Fend

' -----------------------------------------------------------------------------
' PickAndPlace: Realistic 3-Variation Dual-Vision Pick & Place to Mech03 Mag
' -----------------------------------------------------------------------------
Function PickAndPlace(workType As Integer)
	Real basePickX, basePickY
	Real measInX, measInY, measInU
	Real pickCmdX, pickCmdY, pickCmdU
	Real totalPickErrX, totalPickErrY, totalPickErrU
	Real measPickX, measPickY, measPickU
	Real targetMagX, targetMagY, targetMagU
	Real measFixX, measFixY, measFixU
	Real placeCmdX, placeCmdY, placeCmdU
	Real actualX, actualY, actualU
	Real errX, errY, errDist, errU
	String modeTag$, judge$

	g_WorkpieceType = workType
	g_RobotState = 1

	Select workType
		Case 1
			g_LastFedName$ = "YELLOW_RIGHT"
			basePickX = 320.0
			basePickY = 210.0
			targetMagU = 90.0
		Case 2
			g_LastFedName$ = "YELLOW_LEFT"
			basePickX = 320.0
			basePickY = 150.0
			targetMagU = -90.0
		Case 3
			g_LastFedName$ = "SILVER_RIGHT"
			basePickX = 320.0
			basePickY = 90.0
			targetMagU = 90.0
		Case 4
			g_LastFedName$ = "SILVER_LEFT"
			basePickX = 320.0
			basePickY = 30.0
			targetMagU = -90.0
		Default
			g_LastFedName$ = "YELLOW_LEFT"
			workType = 2
			basePickX = 320.0
			basePickY = 150.0
			targetMagU = -90.0
	Send

	If Not g_ReuseVariations Then
		Call Vis_GenerateVariations
		g_In_dX  = g_In_dX  * 0.55
		g_In_dY  = g_In_dY  * 0.55
		g_In_dU  = g_In_dU  * 0.65
		g_Fix_dX = g_Fix_dX * 0.55
		g_Fix_dY = g_Fix_dY * 0.55
		g_Fix_dU = g_Fix_dU * 0.65
	EndIf

	' Visually shift & rotate the 3D supply workpiece so incoming variation is real!
	Call HideAllMagWorkpieces
	Call SetTrayWorkpiecePose(workType, basePickX + g_In_dX, basePickY + g_In_dY, 125.0, g_In_dU)
	Call SetTrayWorkpieceVisible(workType, True)
	Wait 0.3

	If g_EnableTopVision Then
		modeTag$ = "TOP_ON"
	Else
		modeTag$ = "TOP_OFF"
	EndIf

	Print "============================================================"
	Print "C4 Vision Pick & Place -> Mech03 Magazine: ", g_LastFedName$
	If g_EnableTopVision Then
		Print " [Top Vision] ON  (Dual-Camera Full Compensation)"
	Else
		Print " [Top Vision] OFF (Upward Camera Bottom Offset Only)"
	EndIf
	Print " 1) Incoming Var : dX=", FmtStr$(g_In_dX, "0.00"), " dY=", FmtStr$(g_In_dY, "0.00"), " dU=", FmtStr$(g_In_dU, "0.00")
	Print " 2) Pick Slip Var: dX=", FmtStr$(g_Pick_dX, "0.00"), " dY=", FmtStr$(g_Pick_dY, "0.00"), " dU=", FmtStr$(g_Pick_dU, "0.00")
	Print " 3) Magazine Var : dX=", FmtStr$(g_Fix_dX, "0.00"), " dY=", FmtStr$(g_Fix_dY, "0.00"), " dU=", FmtStr$(g_Fix_dU, "0.00")

	' === STEP 1: Supply Tray Inspection & Pick ===
	Go P0
	If g_EnableTopVision Then
		' Strobe directly over the actual supply workpiece
		Call FlashTopCamAt(basePickX + g_In_dX, basePickY + g_In_dY, 210.0)
		' Realistic sub-pixel camera measurement (+/-0.03 mm, +/-0.04 deg)
		measInX = g_In_dX + (Rnd(1) - 0.5) * 0.06
		measInY = g_In_dY + (Rnd(1) - 0.5) * 0.06
		measInU = g_In_dU + (Rnd(1) - 0.5) * 0.08
		Print " [Top Cam - Supply] Detected: dX=", FmtStr$(measInX, "0.00"), " dY=", FmtStr$(measInY, "0.00"), " dU=", FmtStr$(measInU, "0.00")
		pickCmdX = basePickX + measInX
		pickCmdY = basePickY + measInY
		pickCmdU = 90.0 + measInU
	Else
		Print " [Top Cam - Supply] SKIPPED (Blind pick at nominal tray center)"
		pickCmdX = basePickX
		pickCmdY = basePickY
		pickCmdU = 90.0
	EndIf

	Go XY(pickCmdX, pickCmdY, 225.0, pickCmdU, 0.0, 180.0) LJM
	Move Here :Z(140.0)
	MemOn 0
	Call SetTrayWorkpieceVisible(workType, False)
	Wait 0.25
	Move Here :Z(235.0)

	' True held workpiece offset relative to gripper center (blind error + suction slip)
	totalPickErrX = ((basePickX + g_In_dX) - pickCmdX) + g_Pick_dX
	totalPickErrY = ((basePickY + g_In_dY) - pickCmdY) + g_Pick_dY
	totalPickErrU = (g_In_dU - (pickCmdU - 90.0)) + g_Pick_dU

	' === STEP 2: Center Fixed Upward Camera (Real 3D Part Held Above Lens) ===
	g_RobotState = 2
	Go XY(-150.0, 330.0, 225.0, 90.0, 0.0, 180.0) LJM
	' Display actual skewed workpiece held under gripper above upward camera!
	Call SetTrayWorkpiecePose(workType, -150.0 + totalPickErrX, 330.0 + totalPickErrY, 182.0, totalPickErrU)
	Call SetTrayWorkpieceVisible(workType, True)
	Wait 0.15
	SimSet Vis_UpCam_Flash.Visible, True
	Wait 0.25
	SimSet Vis_UpCam_Flash.Visible, False
	Wait 0.10
	SimSet Vis_UpCam_Flash.Visible, True
	Wait 0.25
	SimSet Vis_UpCam_Flash.Visible, False

	' Realistic upward camera measurement (+/-0.02 mm, +/-0.03 deg)
	measPickX = totalPickErrX + (Rnd(1) - 0.5) * 0.04
	measPickY = totalPickErrY + (Rnd(1) - 0.5) * 0.04
	measPickU = totalPickErrU + (Rnd(1) - 0.5) * 0.06
	Print " [Upward Cam - Bottom] Measured: dX=", FmtStr$(measPickX, "0.00"), " dY=", FmtStr$(measPickY, "0.00"), " dU=", FmtStr$(measPickU, "0.00")
	Call SetTrayWorkpieceVisible(workType, False)

	' === STEP 3: Mechatronics C3 Magazine Inspection & Place (0, 355) ===
	targetMagX = 0.0 + g_Fix_dX
	targetMagY = 355.0 + g_Fix_dY

	If g_EnableTopVision Then
		Call FlashTopCamAt(targetMagX, targetMagY, 215.0)
		measFixX = g_Fix_dX + (Rnd(1) - 0.5) * 0.06
		measFixY = g_Fix_dY + (Rnd(1) - 0.5) * 0.06
		measFixU = g_Fix_dU + (Rnd(1) - 0.5) * 0.08
		Print " [Top Cam - Magazine] Detected: dX=", FmtStr$(measFixX, "0.00"), " dY=", FmtStr$(measFixY, "0.00"), " dU=", FmtStr$(measFixU, "0.00")
		placeCmdX = (0.0 + measFixX) - measPickX
		placeCmdY = (355.0 + measFixY) - measPickY
		placeCmdU = targetMagU + measFixU - measPickU
	Else
		Print " [Top Cam - Magazine] SKIPPED (Places at nominal magazine center)"
		placeCmdX = 0.0 - measPickX
		placeCmdY = 355.0 - measPickY
		placeCmdU = targetMagU - measPickU
	EndIf

	Go XY(placeCmdX, placeCmdY, 310.0, placeCmdU, 0.0, 180.0) LJM
	Move Here :Z(220.0)
	MemOff 0

	' True placed workpiece pose in world coordinates
	actualX = placeCmdX + totalPickErrX
	actualY = placeCmdY + totalPickErrY
	actualU = placeCmdU + totalPickErrU
	errX = actualX - targetMagX
	errY = actualY - targetMagY
	errDist = Sqr(errX * errX + errY * errY)
	errU = actualU - (targetMagU + g_Fix_dU)

	If errDist <= 0.50 And Abs(errU) <= 0.50 Then
		judge$ = "PASS"
	Else
		judge$ = "NG"
	EndIf

	' Visually render the placed workpiece at its TRUE error offset & angle in the magazine!
	Call ShowMagWorkpieceAt(workType, 0.0 + errX, 355.0 + errY, errU)
	Wait 0.3

	Print " [VISION RESULT] Mode=", modeTag$, " | Err dX=", FmtStr$(errX, "0.00"), " dY=", FmtStr$(errY, "0.00"), " Dist=", FmtStr$(errDist, "0.00"), " mm | dU=", FmtStr$(errU, "0.00"), " deg | ", judge$
	Call SendVisionResultToNet(modeTag$, g_LastFedName$, errX, errY, errDist, errU, judge$)

	Move Here :Z(310.0)
	MemOn 1
	Wait 0.25
	MemOff 1
	Go P0

	' Restore supply tray workpiece neatly for next cycle
	Call SetTrayWorkpiecePose(workType, basePickX, basePickY, 125.0, 0.0)
	Call SetTrayWorkpieceVisible(workType, True)

	g_RobotState = 3
	Print "C4 Placed to Mech03 Magazine (Vision Checked): ", g_LastFedName$
	Print "============================================================"
Fend

' =============================================================================
' Dual-Vision 3-Variation 3D Simulator Module (Dedicated 3-Station Bonding Zone)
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
	Call SendVisionStateToNet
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
	Real measInX, measInY, measInU
	Real measPickX, measPickY, measPickU
	Real measFixX, measFixY, measFixU
	Real pickCmdX, pickCmdY, pickCmdU
	Real totalPickErrX, totalPickErrY, totalPickErrU
	Real placeCmdX, placeCmdY, placeCmdU
	Real actualPartX, actualPartY, actualPartU
	Real finalErrX, finalErrY, finalErrDist, finalErrU
	Real rad, cosA, sinA, nOffX, nOffY
	String modeTag$, judge$

	inX  = -320.0 + g_In_dX
	inY  =  180.0 + g_In_dY
	inU  =   g_In_dU

	fixX =  260.0 + g_Fix_dX
	fixY =  320.0 + g_Fix_dY
	fixU =   g_Fix_dU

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

	If g_EnableTopVision Then
		modeTag$ = "TOP_ON"
	Else
		modeTag$ = "TOP_OFF"
	EndIf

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
		SimSet Vis_TopCamL_Flash.Visible, True
		Wait 0.35
		SimSet Vis_TopCamL_Flash.Visible, False
		measInX = g_In_dX + (Rnd(1) - 0.5) * 0.06
		measInY = g_In_dY + (Rnd(1) - 0.5) * 0.06
		measInU = g_In_dU + (Rnd(1) - 0.5) * 0.08
		pickCmdX = -320.0 + measInX
		pickCmdY =  180.0 + measInY
		pickCmdU =   90.0 + measInU
	Else
		pickCmdX = -320.0
		pickCmdY =  180.0
		pickCmdU =   90.0
	EndIf

	Go XY(pickCmdX, pickCmdY, 230.0, pickCmdU, 0.0, 180.0) LJM
	Move Here :Z(140.0)
	MemOn 0
	SimSet Vis_InPart_Body.Visible, False
	SimSet Vis_InPart_Notch.Visible, False
	Wait 0.25
	Move Here :Z(240.0)

	totalPickErrX = (inX - pickCmdX) + g_Pick_dX
	totalPickErrY = (inY - pickCmdY) + g_Pick_dY
	totalPickErrU = (inU - (pickCmdU - 90.0)) + g_Pick_dU

	' === STEP 2: Center Fixed Upward Camera (Show Held Part Above Lens!) ===
	Go XY(-150.0, 330.0, 225.0, 90.0, 0.0, 180.0) LJM
	SimSet Vis_InPart_Body.PositionX, -150.0 + totalPickErrX
	SimSet Vis_InPart_Body.PositionY,  330.0 + totalPickErrY
	SimSet Vis_InPart_Body.PositionZ,  182.0
	SimSet Vis_InPart_Body.RotationZ,  totalPickErrU
	rad = totalPickErrU * 3.14159265 / 180.0
	cosA = Cos(rad)
	sinA = Sin(rad)
	SimSet Vis_InPart_Notch.PositionX, -150.0 + totalPickErrX - 20.0 * cosA
	SimSet Vis_InPart_Notch.PositionY,  330.0 + totalPickErrY - 20.0 * sinA
	SimSet Vis_InPart_Notch.PositionZ,  190.0
	SimSet Vis_InPart_Notch.RotationZ,  totalPickErrU
	SimSet Vis_InPart_Body.Visible, True
	SimSet Vis_InPart_Notch.Visible, True
	Wait 0.15

	SimSet Vis_UpCam_Flash.Visible, True
	Wait 0.35
	SimSet Vis_UpCam_Flash.Visible, False

	measPickX = totalPickErrX + (Rnd(1) - 0.5) * 0.04
	measPickY = totalPickErrY + (Rnd(1) - 0.5) * 0.04
	measPickU = totalPickErrU + (Rnd(1) - 0.5) * 0.06
	Print " [Upward Cam] Measured bottom offset: dX=", FmtStr$(measPickX, "0.00"), " dY=", FmtStr$(measPickY, "0.00"), " dU=", FmtStr$(measPickU, "0.00")
	SimSet Vis_InPart_Body.Visible, False
	SimSet Vis_InPart_Notch.Visible, False

	' === STEP 3: Right Target Fixture Station (Place) ===
	If g_EnableTopVision Then
		SimSet Vis_TopCamR_Flash.Visible, True
		Wait 0.35
		SimSet Vis_TopCamR_Flash.Visible, False
		measFixX = g_Fix_dX + (Rnd(1) - 0.5) * 0.06
		measFixY = g_Fix_dY + (Rnd(1) - 0.5) * 0.06
		measFixU = g_Fix_dU + (Rnd(1) - 0.5) * 0.08
		Print " [Top Vision] Measured fixture offset: dX=", FmtStr$(measFixX, "0.00"), " dY=", FmtStr$(measFixY, "0.00"), " dU=", FmtStr$(measFixU, "0.00")

		placeCmdX = (260.0 + measFixX) - measPickX
		placeCmdY = (320.0 + measFixY) - measPickY
		placeCmdU = 90.0 + measFixU - measPickU
	Else
		placeCmdX = 260.0 - measPickX
		placeCmdY = 320.0 - measPickY
		placeCmdU =  90.0 - measPickU
	EndIf

	Go XY(placeCmdX, placeCmdY, 240.0, placeCmdU, 0.0, 180.0) LJM
	Move Here :Z(146.0)
	MemOff 0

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
	Move Here :Z(250.0)
	Go P0

	finalErrX = actualPartX - fixX
	finalErrY = actualPartY - fixY
	finalErrDist = Sqr(finalErrX * finalErrX + finalErrY * finalErrY)
	finalErrU = actualPartU - fixU

	If finalErrDist <= 0.50 And Abs(finalErrU) <= 0.50 Then
		judge$ = "PASS"
	Else
		judge$ = "NG"
	EndIf

	Print " [RESULT] Final Bonding Error vs Target Fixture:"
	Print "          dX=", FmtStr$(finalErrX, "0.00"), " mm | dY=", FmtStr$(finalErrY, "0.00"), " mm | Dist=", FmtStr$(finalErrDist, "0.00"), " mm | dU=", FmtStr$(finalErrU, "0.00"), " deg | ", judge$
	Call SendVisionResultToNet(modeTag$, "BOND_FIXTURE", finalErrX, finalErrY, finalErrDist, finalErrU, judge$)
	Print "------------------------------------------------------------"
Fend
