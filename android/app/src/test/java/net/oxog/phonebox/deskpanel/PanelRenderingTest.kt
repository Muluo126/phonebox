package net.oxog.phonebox.deskpanel

import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

class PanelRenderingTest {
    @Test fun affectedLegacyHuaweiUsesSoftware() {
        assertTrue(PanelRendering.software("HUAWEI", "hi3650", 26))
        assertTrue(PanelRendering.software("Huawei", "HI3650", 24))
    }
    @Test fun unrelatedDevicesAndNewerSystemsKeepHardware() {
        assertFalse(PanelRendering.software("HUAWEI", "hi3660", 26))
        assertFalse(PanelRendering.software("Google", "hi3650", 26))
        assertFalse(PanelRendering.software("HUAWEI", "hi3650", 28))
        assertFalse(PanelRendering.software("Samsung", "exynos", 26))
    }
}
