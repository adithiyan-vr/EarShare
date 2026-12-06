package com.example.earshare.ui.main

import androidx.activity.ComponentActivity
import androidx.compose.ui.test.junit4.createAndroidComposeRule
import androidx.compose.ui.test.onNodeWithText
import com.example.earshare.ui.EarShareApp
import com.example.earshare.ui.theme.EarShareTheme
import org.junit.Before
import org.junit.Rule
import org.junit.Test

class MainScreenTest {

  @get:Rule val composeTestRule = createAndroidComposeRule<ComponentActivity>()

  @Before
  fun setup() {
    composeTestRule.setContent { EarShareTheme { EarShareApp() } }
  }

  @Test
  fun header_isDisplayed() {
    composeTestRule.onNodeWithText("EarShare").assertExists()
    composeTestRule.onNodeWithText("Check my phone").assertExists()
  }
}
