package pl.kinora.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardCapitalization
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import coil.compose.AsyncImage
import kotlin.coroutines.cancellation.CancellationException
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch
import pl.kinora.R
import pl.kinora.data.HttpError
import pl.kinora.data.Jellyfin
import pl.kinora.data.Profile
import pl.kinora.data.ProfileStore
import pl.kinora.data.User
import pl.kinora.data.normalizeServer

private val tileColors = listOf(Color(0xFF2F80ED), Color(0xFFE5484D), Color(0xFF30A46C), Color(0xFFF5A524), Color(0xFF8E4EC6))

@Composable
private fun Tile(name: String, image: String?, color: Color, modifier: Modifier = Modifier, onClick: () -> Unit) {
    Column(modifier.width(112.dp), horizontalAlignment = Alignment.CenterHorizontally) {
        Box(
            Modifier.size(104.dp).tvFocus().clip(RoundedCornerShape(10.dp)).background(color).clickable(onClick = onClick),
            Alignment.Center,
        ) {
            Text(name.take(1).uppercase(), fontSize = 40.sp, color = Color.White)
            AsyncImage(image, name, Modifier.fillMaxSize(), contentScale = ContentScale.Crop)
        }
        Text(name, Modifier.padding(top = 10.dp), textAlign = TextAlign.Center, maxLines = 1)
    }
}

@OptIn(ExperimentalLayoutApi::class)
@Composable
fun ProfilesScreen(store: ProfileStore, onPick: (Profile) -> Unit, onAdd: (String) -> Unit) {
    var profiles by remember { mutableStateOf(store.all()) }
    var managing by remember { mutableStateOf(false) }
    Column(
        Modifier.fillMaxSize().verticalScroll(rememberScrollState()).padding(24.dp),
        Arrangement.Center, Alignment.CenterHorizontally,
    ) {
        Text(stringResource(R.string.who_watches), style = MaterialTheme.typography.headlineMedium)
        FlowRow(
            Modifier.padding(vertical = 32.dp),
            horizontalArrangement = Arrangement.spacedBy(20.dp, Alignment.CenterHorizontally),
            verticalArrangement = Arrangement.spacedBy(20.dp),
        ) {
            profiles.forEachIndexed { i, p ->
                val image = remember(p) { store.client(p).avatar(p.userId, p.imageTag) }
                Tile(
                    if (managing) "✕ ${p.userName}" else p.userName, image, tileColors[i % tileColors.size],
                    Modifier.initialFocus(i == 0),
                ) {
                    if (managing) {
                        store.remove(p)
                        profiles = store.all()
                        managing = profiles.isNotEmpty()
                    } else onPick(p)
                }
            }
            Tile("+", null, Color(0x33FFFFFF), Modifier.initialFocus(profiles.isEmpty())) {
                onAdd(profiles.lastOrNull()?.server.orEmpty())
            }
        }
        if (profiles.isNotEmpty()) {
            FocusButton(stringResource(if (managing) R.string.done else R.string.manage), primary = false) { managing = !managing }
        }
    }
}

@OptIn(ExperimentalLayoutApi::class)
@Composable
fun LoginScreen(store: ProfileStore, initialServer: String, initialUser: String, onDone: (Profile) -> Unit) {
    var server by rememberSaveable { mutableStateOf(initialServer) }
    var user by rememberSaveable { mutableStateOf(initialUser) }
    var password by remember { mutableStateOf("") }
    var busy by remember { mutableStateOf(false) }
    var error by remember { mutableStateOf<Int?>(null) }
    var users by remember { mutableStateOf(emptyList<User>()) }
    val scope = rememberCoroutineScope()

    // Publiczna lista użytkowników serwera, jeśli ją udostępnia.
    LaunchedEffect(server) {
        users = emptyList()
        delay(700)
        val address = normalizeServer(server) ?: return@LaunchedEffect
        users = try {
            Jellyfin(address, store.device("")).publicUsers()
        } catch (e: CancellationException) {
            throw e
        } catch (e: Exception) {
            emptyList()
        }
    }

    fun submit() {
        val address = normalizeServer(server)
        if (address == null) { error = R.string.error_network; return }
        if (busy || user.isBlank()) return
        busy = true
        error = null
        scope.launch {
            try {
                val profile = Jellyfin(address, store.device(user.trim())).login(user.trim(), password)
                store.save(profile)
                onDone(profile)
            } catch (e: CancellationException) {
                throw e
            } catch (e: HttpError) {
                error = if (e.code == 401) R.string.error_auth else R.string.error_network
            } catch (e: Exception) {
                error = R.string.error_network
            }
            busy = false
        }
    }

    Column(Modifier.fillMaxSize().verticalScroll(rememberScrollState()).padding(24.dp), horizontalAlignment = Alignment.CenterHorizontally) {
        Column(Modifier.widthIn(max = 440.dp).fillMaxWidth(), Arrangement.spacedBy(12.dp), Alignment.CenterHorizontally) {
            Text("Kinora", style = MaterialTheme.typography.displaySmall, color = Accent)
            OutlinedTextField(
                server, { server = it }, Modifier.fillMaxWidth().initialFocus(initialServer.isEmpty()),
                label = { Text(stringResource(R.string.server)) }, singleLine = true,
                keyboardOptions = KeyboardOptions(KeyboardCapitalization.None, false, KeyboardType.Uri, ImeAction.Next),
            )
            if (users.isNotEmpty()) {
                FlowRow(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    users.forEach { FocusButton(it.name, primary = it.name == user) { user = it.name } }
                }
            }
            OutlinedTextField(
                user, { user = it }, Modifier.fillMaxWidth(),
                label = { Text(stringResource(R.string.username)) }, singleLine = true,
                keyboardOptions = KeyboardOptions(KeyboardCapitalization.None, false, KeyboardType.Text, ImeAction.Next),
            )
            OutlinedTextField(
                password, { password = it }, Modifier.fillMaxWidth(),
                label = { Text(stringResource(R.string.password)) }, singleLine = true,
                visualTransformation = PasswordVisualTransformation(),
                keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Password, imeAction = ImeAction.Done),
                keyboardActions = KeyboardActions(onDone = { submit() }),
            )
            error?.let { Text(stringResource(it), color = MaterialTheme.colorScheme.error) }
            if (busy) CircularProgressIndicator() else FocusButton(stringResource(R.string.sign_in)) { submit() }
        }
    }
}
