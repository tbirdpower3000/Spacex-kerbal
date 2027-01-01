# Trick's input file for the two-ship simulation. What to fly comes from the file named in NASA_CASE (json, written by jeod_check.py).
import json, os
C = json.load(open(os.environ["NASA_CASE"]))
trick.sim_services.exec_set_trap_sigfpe(C.get("drag", 0) > 0)      # Kerbin lies inside the Earth as far as the air model knows
trick.real_time_disable() if hasattr(trick, "real_time_disable") else None
dynamics.dyn_manager_init.sim_integ_opt = trick.sim_services.Runge_Kutta_4
dynamics.dyn_manager.deriv_ephem_update = True
jeod_time.time_manager_init.initializer = "UTC"
jeod_time.time_manager_init.sim_start_format = trick.TimeEnum.calendar
jeod_time.time_utc.set_date_and_time(*C.get("date", [2027, 1, 5, 0, 0, 0.0]))
jeod_time.time_tai.initialize_from_name = "UTC"
jeod_time.time_ut1.initialize_from_name = "TAI"
jeod_time.time_tt.initialize_from_name = "TAI"
jeod_time.time_gmst.initialize_from_name = "UT1"
jeod_time.time_tai.update_from_name = "Dyn"
jeod_time.time_ut1.update_from_name = "TAI"
jeod_time.time_utc.update_from_name = "TAI"
jeod_time.time_tt.update_from_name = "TAI"
jeod_time.time_gmst.update_from_name = "UT1"
jeod_time.time_utc.true_utc = False
jeod_time.time_ut1.true_ut1 = False
jeod_time.time_converter_tai_utc.override_data_table = True
jeod_time.time_converter_tai_utc.leap_sec_override_val = 37
jeod_time.time_converter_tai_ut1.override_data_table = True
jeod_time.time_converter_tai_ut1.tai_to_ut1_override_val = -37.0
earth.rnp.enable_polar = False
earth.atmos.geo_index_type = trick.METAtmosphere.ATMOS_MET_GI_AP
earth.atmos.geo_index, earth.atmos.F10, earth.atmos.F10B = C.get("sun", [15.7, 128.8, 128.8])
if "mu" in C: earth.gravity_source.mu = C["mu"]      # Kerbin, or exactly our figure for the Earth
def put(s, c, name):
    s.dyn_body.set_name(name); s.dyn_body.integ_frame_name = "Earth.inertial"; s.dyn_body.translational_dynamics = True; s.dyn_body.rotational_dynamics = True
    for g, n, on in ((s.earth_pull, "Earth", True), (s.moon_pull, "Moon", C.get("moon", False)), (s.sun_pull, "Sun", C.get("moon", False))):
        g.source_name = n; g.active = on; g.spherical = not (n == "Earth" and C.get("degree", 0)); g.gradient = True
        if not g.spherical: g.degree = g.order = C["degree"]; g.gradient_degree = g.gradient_order = 2
        s.dyn_body.grav_interaction.add_control(g)
    s.pfix.reference_name = "Earth"
    s.mass_init.set_subject_body(s.dyn_body.mass); s.mass_init.properties.mass = c["mass"]; s.mass_init.properties.position = [0.0, 0.0, 0.0]
    for i in range(3): s.mass_init.properties.inertia[i] = c["inertia"][i]
    s.mass_init.properties.pt_orientation.data_source = trick.Orientation.InputEigenRotation; s.mass_init.properties.pt_orientation.eigen_angle = 0.0; s.mass_init.properties.pt_orientation.eigen_axis = [0.0, 1.0, 0.0]
    dynamics.dyn_manager.add_body_action(s.mass_init)
    for init in (s.trans_init, s.rot_init): init.set_subject_body(s.dyn_body); init.reference_ref_frame_name = "Earth.inertial"; init.body_frame_id = "composite_body"
    s.trans_init.position = c["r"]; s.trans_init.velocity = c["v"]
    s.rot_init.orientation.data_source = trick.Orientation.InputMatrix
    for i in range(3): s.rot_init.orientation.trans[i] = c["axes"][i]
    s.rot_init.ang_velocity = c["w"]
    dynamics.dyn_manager.add_body_action(s.trans_init); dynamics.dyn_manager.add_body_action(s.rot_init)
    s.grav_torque.active = C.get("gravity_torque", False); s.aero_drag.active = C.get("drag", 0) > 0
    s.aero_drag.ballistic_drag.option = trick.DefaultAero.DRAG_OPT_CD; s.aero_drag.ballistic_drag.Cd = 1.0; s.aero_drag.ballistic_drag.area = float(C.get("drag", 0))
    if "list" in c: s.list = c["list"]
put(a, C["a"], "a"); put(b, C["b"], "b")
if "join" in C: trick.add_read(0.01, "b.join(a, %r, %r, %r, %r)" % tuple(C["join"]))
g = trick.sim_services.DRAscii("path"); g.thisown = 0; g.set_cycle(C.get("every", 10.0)); g.freq = trick.sim_services.DR_Always
for s in ("a", "b"):
    f = s + ".dyn_body.composite_body.state."
    for i in range(3): g.add_variable(f + "trans.position[%d]" % i)
    for i in range(3): g.add_variable(f + "trans.velocity[%d]" % i)
    for i in range(3):
        for j in range(3): g.add_variable(f + "rot.T_parent_this[%d][%d]" % (i, j))
    for i in range(3): g.add_variable(f + "rot.ang_vel_this[%d]" % i)
for n in ("a.atmos_state.density", "a.grav_torque.torque[0]", "a.grav_torque.torque[1]", "a.grav_torque.torque[2]", "a.dyn_body.mass.composite_properties.mass"): g.add_variable(n)
for i in range(3): g.add_variable("a.dyn_body.mass.composite_properties.position[%d]" % i)
for i in range(3):
    for j in range(3): g.add_variable("a.dyn_body.mass.composite_properties.inertia[%d][%d]" % (i, j))
trick.add_data_record_group(g)
trick.stop(C["stop"])
