package pl.kinora.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.imePadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.systemBarsPadding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.rounded.ArrowForward
import androidx.compose.material.icons.outlined.Dns
import androidx.compose.material.icons.outlined.Lock
import androidx.compose.material.icons.outlined.Person
import androidx.compose.material.icons.outlined.QrCode2
import androidx.compose.material.icons.outlined.Visibility
import androidx.compose.material.icons.outlined.VisibilityOff
import androidx.compose.material.icons.rounded.Add
import androidx.compose.material.icons.rounded.Close
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Checkbox
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.OutlinedTextFieldDefaults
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
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.platform.LocalSoftwareKeyboardController
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardCapitalization
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.text.input.VisualTransformation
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
import pl.kinora.data.pinMatches
import pl.kinora.data.Profile
import pl.kinora.data.ProfileStore
import pl.kinora.data.User
import pl.kinora.data.findServer

private val tileColors = listOf(Color(0xFF2A8C86), Color(0xFF2F80ED), Color(0xFFB86B77), Color(0xFF20B8A0), Color(0xFFF5A524))

@Composable
private fun Brand(subtitle: Boolean = true) {
    Column(horizontalAlignment = Alignment.CenterHorizontally) {
        LogoMark(Modifier.size(84.dp, 66.dp))
        Text("KINORA", Modifier.padding(top = 12.dp), fontSize = 36.sp, letterSpacing = 10.sp, fontWeight = FontWeight.Bold)
        if (subtitle) Text("PREMIUM CINEMA", fontSize = 11.sp, letterSpacing = 5.sp, color = Muted)
    }
}

@Composable
private fun Field(
    value: String,
    onChange: (String) -> Unit,
    hint: String,
    icon: ImageVector,
    modifier: Modifier = Modifier,
    type: KeyboardType = KeyboardType.Text,
    hidden: Boolean = false,
    trailing: (@Composable () -> Unit)? = null,
    onDone: (() -> Unit)? = null,
) {
    OutlinedTextField(
        value, onChange, modifier.fillMaxWidth().height(58.dp),
        placeholder = { Text(hint, color = Muted, maxLines = 1) },
        leadingIcon = { Icon(icon, null, tint = Muted) },
        trailingIcon = trailing,
        singleLine = true,
        shape = Card,
        colors = OutlinedTextFieldDefaults.colors(
            unfocusedBorderColor = Line, focusedBorderColor = AccentLight,
            unfocusedContainerColor = Color(0x99111C23), focusedContainerColor = Color(0xCC1A2C36),
        ),
        visualTransformation = if (hidden) PasswordVisualTransformation() else VisualTransformation.None,
        keyboardOptions = KeyboardOptions(
            capitalization = KeyboardCapitalization.None, autoCorrectEnabled = false, keyboardType = type,
            imeAction = if (onDone == null) ImeAction.Next else ImeAction.Done,
        ),
        keyboardActions = KeyboardActions(onDone = { onDone?.invoke() }),
    )
}

/** Dwa kroki: adres serwera, potem konto. */
@OptIn(ExperimentalLayoutApi::class)
@Composable
fun LoginScreen(store: ProfileStore, initialServer: String, initialUser: String, onDone: (Profile, Boolean) -> Unit) {
    var address by rememberSaveable { mutableStateOf(initialServer) }
    var server by rememberSaveable { mutableStateOf<String?>(initialServer.takeIf { "://" in it }) }
    var user by rememberSaveable { mutableStateOf(initialUser) }
    var password by remember { mutableStateOf("") }
    var visible by remember { mutableStateOf(false) }
    var remember_ by rememberSaveable { mutableStateOf(true) }
    var busy by remember { mutableStateOf(false) }
    var error by remember { mutableStateOf<Int?>(null) }
    var users by remember { mutableStateOf(emptyList<User>()) }
    var code by remember { mutableStateOf<String?>(null) }
    var secret by remember { mutableStateOf<String?>(null) }
    val scope = rememberCoroutineScope()
    val keyboard = LocalSoftwareKeyboardController.current

    fun attempt(block: suspend () -> Unit) {
        if (busy) return
        // Inaczej Android 11 uważa ją za otwartą: zabiera pilotowi OK i Wstecz, a po filmie wyskakuje na ekran.
        keyboard?.hide()
        busy = true
        error = null
        scope.launch {
            try {
                block()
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

    fun connect() = attempt {
        server = findServer(address, store.device(""))
        if (server == null) error = R.string.error_server
    }

    fun signIn() {
        val target = server ?: return
        if (user.isBlank()) return
        attempt {
            val name = user.trim()
            onDone(Jellyfin(target, store.device(name)).login(name, password), remember_)
        }
    }

    LaunchedEffect(server) {
        users = emptyList()
        val target = server ?: return@LaunchedEffect
        users = try {
            Jellyfin(target, store.device("")).publicUsers()
        } catch (e: CancellationException) {
            throw e
        } catch (e: Exception) {
            emptyList()
        }
    }
    LaunchedEffect(secret) {
        val target = server ?: return@LaunchedEffect
        val pending = secret ?: return@LaunchedEffect
        val api = Jellyfin(target, store.device("quickconnect"))
        while (true) {
            delay(3_000)
            val profile = try {
                api.quickConnectPoll(pending)
            } catch (e: CancellationException) {
                throw e
            } catch (e: Exception) {
                null
            }
            if (profile != null) {
                onDone(profile, remember_)
                break
            }
        }
    }

    BoxWithConstraints(Modifier.fillMaxSize()) {
        val compact = maxHeight < 600.dp
        Aurora(Modifier.fillMaxSize())
        Column(
            Modifier.fillMaxSize().systemBarsPadding().imePadding().verticalScroll(rememberScrollState())
                .padding(horizontal = 28.dp, vertical = if (compact) 16.dp else 28.dp),
            horizontalAlignment = Alignment.CenterHorizontally,
        ) {
            Column(Modifier.widthIn(max = 420.dp).fillMaxWidth(), Arrangement.spacedBy(14.dp), Alignment.CenterHorizontally) {
                if (compact) Row(verticalAlignment = Alignment.CenterVertically) {
                    LogoMark(Modifier.size(34.dp, 28.dp))
                    Text("KINORA", Modifier.padding(start = 10.dp), fontSize = 22.sp, letterSpacing = 4.sp, fontWeight = FontWeight.Bold)
                } else Brand()
                Text(
                    stringResource(if (server == null) R.string.connect_title else R.string.login_title),
                    Modifier.padding(top = if (compact) 0.dp else 36.dp), fontSize = 24.sp, fontWeight = FontWeight.Bold, textAlign = TextAlign.Center,
                )
                Text(
                    stringResource(if (server == null) R.string.connect_hint else R.string.login_hint),
                    color = Muted, textAlign = TextAlign.Center,
                )
                if (server == null) {
                    Field(
                        address, { address = it }, stringResource(R.string.server), Icons.Outlined.Dns,
                        Modifier.testTag("server").initialFocus(), KeyboardType.Uri, onDone = { connect() },
                    )
                } else {
                    val target = server!!
                    FocusButton(target.substringAfter("://") + "  ✎", primary = false) { server = null; secret = null; code = null }
                    if (target.startsWith("http://")) Text(stringResource(R.string.insecure), color = Color(0xFFFFC46B), fontSize = 12.sp)
                    if (users.isNotEmpty()) {
                        FlowRow(horizontalArrangement = Arrangement.spacedBy(8.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                            users.forEach { FocusButton(it.name, primary = it.name == user) { user = it.name } }
                        }
                    }
                    Field(user, { user = it }, stringResource(R.string.username), Icons.Outlined.Person, Modifier.testTag("user"))
                    Field(
                        password, { password = it }, stringResource(R.string.password), Icons.Outlined.Lock,
                        Modifier.testTag("password"), KeyboardType.Password, hidden = !visible,
                        trailing = {
                            IconButton({ visible = !visible }) {
                                Icon(if (visible) Icons.Outlined.Visibility else Icons.Outlined.VisibilityOff, null, tint = Muted)
                            }
                        },
                        onDone = { signIn() },
                    )
                    Row(
                        Modifier.fillMaxWidth().clip(Card).clickable { remember_ = !remember_ },
                        verticalAlignment = Alignment.CenterVertically,
                    ) {
                        Checkbox(remember_, { remember_ = it })
                        Text(stringResource(R.string.remember_me), fontSize = 14.sp)
                    }
                }
                error?.let { Text(stringResource(it), color = MaterialTheme.colorScheme.error, textAlign = TextAlign.Center) }
                if (busy) CircularProgressIndicator(color = Accent)
                else FocusButton(
                    stringResource(if (server == null) R.string.next else R.string.sign_in),
                    Modifier.fillMaxWidth().testTag("submit"), icon = Icons.AutoMirrored.Rounded.ArrowForward,
                ) { if (server == null) connect() else signIn() }
                if (server != null) {
                    val shown = code
                    if (shown == null) {
                        FocusButton(stringResource(R.string.quick_connect), primary = false, icon = Icons.Outlined.QrCode2) {
                            val target = server!!
                            attempt {
                                val started = Jellyfin(target, store.device("quickconnect")).quickConnectStart()
                                code = started.code
                                secret = started.secret
                            }
                        }
                    } else {
                        Text(shown, fontSize = 36.sp, letterSpacing = 8.sp, fontWeight = FontWeight.Bold, color = AccentLight)
                        Text(stringResource(R.string.quick_connect_hint), color = Muted, textAlign = TextAlign.Center, fontSize = 13.sp)
                    }
                }
                Text(stringResource(R.string.no_account), Modifier.padding(top = 12.dp), color = Muted, fontSize = 13.sp, textAlign = TextAlign.Center)
            }
        }
    }
}

@Composable
private fun Tile(name: String, image: String?, color: Color, modifier: Modifier, icon: ImageVector?, locked: Boolean = false, onClick: () -> Unit) {
    Column(modifier.width(112.dp), horizontalAlignment = Alignment.CenterHorizontally) {
        Box(
            Modifier.size(104.dp).tvFocus(CircleShape).clip(CircleShape).background(color)
                .border(2.dp, AccentLight, CircleShape).clickable(onClick = onClick),
            Alignment.Center,
        ) {
            if (icon != null) Icon(icon, null, Modifier.size(44.dp), tint = Color.White)
            else Text(name.take(1).uppercase(), fontSize = 40.sp, fontWeight = FontWeight.Bold)
            AsyncImage(image, name, Modifier.fillMaxSize(), contentScale = ContentScale.Crop)
        }
        Row(Modifier.padding(top = 10.dp), verticalAlignment = Alignment.CenterVertically) {
            if (locked) Icon(Icons.Outlined.Lock, stringResource(R.string.pin_locked), Modifier.padding(end = 4.dp).size(14.dp), tint = AccentLight)
            Text(name, textAlign = TextAlign.Center, maxLines = 1)
        }
    }
}

@OptIn(ExperimentalLayoutApi::class)
@Composable
fun ProfilesScreen(store: ProfileStore, current: Profile?, onPick: (Profile) -> Unit, onAdd: (String) -> Unit) {
    var profiles by remember { mutableStateOf(store.all().let { saved -> if (current != null && saved.none { it.userId == current.userId }) saved + current else saved }) }
    var managing by remember { mutableStateOf(false) }
    // Profil z PIN-em, który czeka na jego wpisanie (do wejścia albo usunięcia).
    var asking by remember { mutableStateOf<Profile?>(null) }
    var forgot by remember { mutableStateOf<Profile?>(null) }
    fun remove(p: Profile) {
        store.remove(p)
        profiles = store.all()
        managing = profiles.isNotEmpty()
    }
    asking?.let { p ->
        PinDialog(
            stringResource(R.string.pin_enter, p.userName),
            onDismiss = { asking = null },
            onForgot = { asking = null; forgot = p },
        ) { entered ->
            p.pinMatches(entered).also { ok ->
                if (ok) {
                    asking = null
                    if (managing) remove(p) else onPick(p)
                }
            }
        }
    }
    forgot?.let { p ->
        AlertDialog(
            onDismissRequest = { forgot = null },
            title = { Text(stringResource(R.string.pin_forgot)) },
            text = { Text(stringResource(R.string.pin_forgot_hint, p.userName)) },
            confirmButton = { FocusButton(stringResource(R.string.pin_remove_profile)) { remove(p); forgot = null } },
            dismissButton = { FocusButton(stringResource(R.string.cancel), Modifier.initialFocus(), primary = false) { forgot = null } },
        )
    }
    Box(Modifier.fillMaxSize()) {
        Aurora(Modifier.fillMaxSize())
        Column(
            Modifier.fillMaxSize().systemBarsPadding().verticalScroll(rememberScrollState()).padding(24.dp),
            Arrangement.Center, Alignment.CenterHorizontally,
        ) {
            Brand(subtitle = false)
            Text(stringResource(R.string.who_watches), Modifier.padding(top = 40.dp), fontSize = 24.sp, fontWeight = FontWeight.Bold)
            FlowRow(
                Modifier.padding(vertical = 32.dp),
                horizontalArrangement = Arrangement.spacedBy(20.dp, Alignment.CenterHorizontally),
                verticalArrangement = Arrangement.spacedBy(20.dp),
            ) {
                profiles.forEachIndexed { i, p ->
                    val image = remember(p) { store.client(p).avatar(p.userId, p.imageTag) }
                    Tile(
                        p.userName, image, tileColors[i % tileColors.size], Modifier.initialFocus(i == 0),
                        Icons.Rounded.Close.takeIf { managing }, locked = p.pin != null,
                    ) {
                        when {
                            p.pin != null -> asking = p
                            managing -> remove(p)
                            else -> onPick(p)
                        }
                    }
                }
                Tile(stringResource(R.string.add_profile), null, Panel, Modifier.initialFocus(profiles.isEmpty()), Icons.Rounded.Add) {
                    onAdd(profiles.lastOrNull()?.server.orEmpty())
                }
            }
            if (profiles.isNotEmpty()) {
                FocusButton(stringResource(if (managing) R.string.done else R.string.manage), primary = false) { managing = !managing }
            }
        }
    }
}
